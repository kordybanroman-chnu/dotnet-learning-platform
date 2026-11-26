namespace Auth.Api.Services;

public sealed class JwtSettings
{
    public string Issuer { get; set; } = "platform-auth";
    public string Audience { get; set; } = "platform-api";
    public string SecretKey { get; set; } = "";
    public int AccessTokenMinutes { get; set; } = 15;
    public int RefreshTokenDays { get; set; } = 7;
}
