using Auth.Api.Data;

namespace Auth.Api.Services;

public interface IRefreshTokenService
{
    Task<IssuedRefreshToken> IssueAsync(
        string userId,
        string? createdByIp,
        string? userAgent,
        CancellationToken ct);

    Task<RotatedRefreshToken?> RotateAsync(
        string rawToken,
        string? createdByIp,
        string? userAgent,
        CancellationToken ct);

    Task<bool> RevokeAsync(string rawToken, CancellationToken ct);
    Task RevokeAllAsync(string userId, CancellationToken ct);
    Task<IReadOnlyList<RefreshToken>> GetHistoryAsync(string userId, CancellationToken ct);
}

public sealed record IssuedRefreshToken(string RawToken, DateTime ExpiresAt);
public sealed record RotatedRefreshToken(string UserId, string RawToken, DateTime ExpiresAt);
