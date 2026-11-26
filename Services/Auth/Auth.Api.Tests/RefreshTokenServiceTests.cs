using Auth.Api.Data;
using Auth.Api.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Auth.Api.Tests;

public sealed class RefreshTokenServiceTests
{
    private static readonly JwtSettings Settings = new()
    {
        RefreshTokenDays = 7
    };

    [Fact]
    public async Task Rotate_RevokesOldTokenAndCreatesNew()
    {
        await using var db = CreateDb();
        var service = new RefreshTokenService(db, Options.Create(Settings));

        var issued = await service.IssueAsync("user-1", "127.0.0.1", "tests", CancellationToken.None);
        var rotated = await service.RotateAsync(issued.RawToken, "127.0.0.1", "tests", CancellationToken.None);

        Assert.NotNull(rotated);
        Assert.Equal("user-1", rotated!.UserId);
        Assert.NotEqual(issued.RawToken, rotated.RawToken);

        var history = await service.GetHistoryAsync("user-1", CancellationToken.None);
        Assert.Equal(2, history.Count);
        Assert.Single(history, x => x.RevokedAt is not null);
        Assert.Single(history, x => x.RevokedAt is null);
    }

    [Fact]
    public async Task ReusedRevokedToken_RevokesAllActiveTokens()
    {
        await using var db = CreateDb();
        var service = new RefreshTokenService(db, Options.Create(Settings));

        var issued = await service.IssueAsync("user-1", null, null, CancellationToken.None);
        var rotated = await service.RotateAsync(issued.RawToken, null, null, CancellationToken.None);

        var reused = await service.RotateAsync(issued.RawToken, null, null, CancellationToken.None);

        Assert.Null(reused);
        var history = await service.GetHistoryAsync("user-1", CancellationToken.None);
        Assert.All(history, token => Assert.NotNull(token.RevokedAt));
        Assert.NotNull(rotated);
    }

    [Fact]
    public async Task Revoke_RevokesOnlyRequestedToken()
    {
        await using var db = CreateDb();
        var service = new RefreshTokenService(db, Options.Create(Settings));

        var first = await service.IssueAsync("user-1", null, null, CancellationToken.None);
        var second = await service.IssueAsync("user-1", null, null, CancellationToken.None);

        Assert.True(await service.RevokeAsync(first.RawToken, CancellationToken.None));

        var history = await service.GetHistoryAsync("user-1", CancellationToken.None);
        Assert.Single(history, x => x.RevokedAt is not null);
        Assert.Single(history, x => x.RevokedAt is null);
        Assert.NotEqual(first.RawToken, second.RawToken);
    }

    private static ApplicationDbContext CreateDb()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;

        return new ApplicationDbContext(options);
    }
}
