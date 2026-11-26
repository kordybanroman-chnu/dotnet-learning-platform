using System.IdentityModel.Tokens.Jwt;
using Auth.Api.Data;
using Auth.Api.Services;
using Microsoft.Extensions.Options;

namespace Auth.Api.Tests;

public sealed class JwtTokenServiceTests
{
    private static readonly JwtSettings Settings = new()
    {
        Issuer = "platform-auth",
        Audience = "platform-api",
        SecretKey = "platform-development-jwt-secret-key-0123456789abcdef",
        AccessTokenMinutes = 15,
        RefreshTokenDays = 7
    };

    [Fact]
    public void GenerateAccessToken_ContainsIdentityAndRoles()
    {
        var service = CreateService();
        var user = new ApplicationUser
        {
            Id = "user-1",
            UserName = "alice",
            Email = "alice@example.com"
        };

        var result = service.GenerateAccessToken(user, ["User", "Admin"]);
        var principal = service.ValidateToken(result.Token);

        Assert.NotNull(principal);
        Assert.Equal("user-1", principal!.FindFirst(JwtRegisteredClaimNames.Sub)?.Value);
        Assert.Equal("alice", principal.FindFirst(JwtRegisteredClaimNames.UniqueName)?.Value);
        Assert.True(principal.IsInRole("User"));
        Assert.True(principal.IsInRole("Admin"));
    }

    [Fact]
    public void GenerateAccessToken_ExpiresInFifteenMinutes()
    {
        var service = CreateService();

        var result = service.GenerateAccessToken(
            new ApplicationUser { Id = "user-1", UserName = "alice" },
            ["User"]);

        var lifetime = result.ExpiresAt - DateTime.UtcNow;
        Assert.InRange(lifetime.TotalMinutes, 14.5, 15.5);
    }

    [Fact]
    public void ValidateToken_RejectsTamperedToken()
    {
        var service = CreateService();
        var result = service.GenerateAccessToken(
            new ApplicationUser { Id = "user-1", UserName = "alice" },
            ["User"]);

        Assert.Null(service.ValidateToken(result.Token + "x"));
    }

    private static JwtTokenService CreateService() => new(Options.Create(Settings));
}
