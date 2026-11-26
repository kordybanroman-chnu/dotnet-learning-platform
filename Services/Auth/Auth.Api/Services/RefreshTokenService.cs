using System.Security.Cryptography;
using System.Text;
using Auth.Api.Data;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Auth.Api.Services;

public sealed class RefreshTokenService(ApplicationDbContext db, IOptions<JwtSettings> options)
    : IRefreshTokenService
{
    private readonly JwtSettings _settings = options.Value;

    public async Task<IssuedRefreshToken> IssueAsync(
        string userId,
        string? createdByIp,
        string? userAgent,
        CancellationToken ct)
    {
        var rawToken = GenerateRawToken();
        var expiresAt = DateTime.UtcNow.AddDays(_settings.RefreshTokenDays);

        db.RefreshTokens.Add(new RefreshToken
        {
            UserId = userId,
            TokenHash = Hash(rawToken),
            CreatedAt = DateTime.UtcNow,
            ExpiresAt = expiresAt,
            CreatedByIp = createdByIp,
            UserAgent = userAgent
        });

        await db.SaveChangesAsync(ct);
        return new IssuedRefreshToken(rawToken, expiresAt);
    }

    public async Task<RotatedRefreshToken?> RotateAsync(
        string rawToken,
        string? createdByIp,
        string? userAgent,
        CancellationToken ct)
    {
        var hash = Hash(rawToken);
        var existing = await db.RefreshTokens
            .SingleOrDefaultAsync(x => x.TokenHash == hash, ct);

        if (existing is null)
            return null;

        if (!existing.IsActive)
        {
            await RevokeAllAsync(existing.UserId, ct);
            return null;
        }

        var newRawToken = GenerateRawToken();
        var newHash = Hash(newRawToken);
        var expiresAt = DateTime.UtcNow.AddDays(_settings.RefreshTokenDays);

        existing.RevokedAt = DateTime.UtcNow;
        existing.ReplacedByTokenHash = newHash;

        db.RefreshTokens.Add(new RefreshToken
        {
            UserId = existing.UserId,
            TokenHash = newHash,
            CreatedAt = DateTime.UtcNow,
            ExpiresAt = expiresAt,
            CreatedByIp = createdByIp,
            UserAgent = userAgent
        });

        await db.SaveChangesAsync(ct);

        return new RotatedRefreshToken(existing.UserId, newRawToken, expiresAt);
    }

    public async Task<bool> RevokeAsync(string rawToken, CancellationToken ct)
    {
        var hash = Hash(rawToken);
        var token = await db.RefreshTokens
            .SingleOrDefaultAsync(x => x.TokenHash == hash && x.RevokedAt == null, ct);

        if (token is null)
            return false;

        token.RevokedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
        return true;
    }

    public async Task RevokeAllAsync(string userId, CancellationToken ct)
    {
        var active = await db.RefreshTokens
            .Where(x => x.UserId == userId && x.RevokedAt == null)
            .ToListAsync(ct);

        foreach (var token in active)
            token.RevokedAt = DateTime.UtcNow;

        await db.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyList<RefreshToken>> GetHistoryAsync(string userId, CancellationToken ct) =>
        await db.RefreshTokens
            .AsNoTracking()
            .Where(x => x.UserId == userId)
            .OrderByDescending(x => x.CreatedAt)
            .ToListAsync(ct);

    private static string GenerateRawToken() =>
        WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(64));

    private static string Hash(string rawToken) =>
        Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(rawToken)));
}
