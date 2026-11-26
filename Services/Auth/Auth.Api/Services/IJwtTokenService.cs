using System.Security.Claims;
using Auth.Api.Data;

namespace Auth.Api.Services;

public interface IJwtTokenService
{
    AccessTokenResult GenerateAccessToken(ApplicationUser user, IReadOnlyCollection<string> roles);
    string GenerateRefreshToken();
    ClaimsPrincipal? ValidateToken(string token);
    DateTime GetRefreshTokenExpiration();
}

public sealed record AccessTokenResult(string Token, DateTime ExpiresAt);
