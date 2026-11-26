using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.IdentityModel.Tokens;

namespace Platform.Authorization;

public static class PlatformAuthenticationExtensions
{
    private const string DevelopmentSecretKey =
        "platform-development-jwt-secret-key-0123456789abcdef";

    public static IHostApplicationBuilder AddPlatformAuthentication(
        this IHostApplicationBuilder builder,
        string audience,
        bool useKeycloak = true)
    {
        var configuration = builder.Configuration;
        var isDevelopment = builder.Environment.IsDevelopment();
        var authIssuer = configuration["Jwt:Issuer"] ?? PlatformAuthenticationDefaults.DefaultAuthIssuer;
        var authAudience = configuration["Jwt:Audience"] ?? PlatformAuthenticationDefaults.DefaultAuthAudience;
        var issuerAuthority = configuration["IdentityServer:Authority"] ?? "http://localhost:5005";

        var authentication = builder.Services
            .AddAuthentication(options =>
            {
                options.DefaultScheme = PlatformAuthenticationDefaults.PolicyScheme;
                options.DefaultAuthenticateScheme = PlatformAuthenticationDefaults.PolicyScheme;
                options.DefaultChallengeScheme = PlatformAuthenticationDefaults.PolicyScheme;
            })
            .AddPolicyScheme(
                PlatformAuthenticationDefaults.PolicyScheme,
                PlatformAuthenticationDefaults.PolicyScheme,
                options => options.ForwardDefaultSelector = context =>
                    SelectScheme(context, authIssuer, useKeycloak))
            .AddJwtBearer(
                PlatformAuthenticationDefaults.AuthJwtScheme,
                options => ConfigureAuthJwt(options, configuration, authIssuer, authAudience))
            .AddJwtBearer(
                PlatformAuthenticationDefaults.IdentityServerScheme,
                options => ConfigureIdentityServer(options, issuerAuthority, audience, isDevelopment));

        if (useKeycloak)
        {
            authentication.AddKeycloakJwtBearer(
                PlatformAuthenticationDefaults.KeycloakServiceName,
                PlatformAuthenticationDefaults.KeycloakRealm,
                PlatformAuthenticationDefaults.KeycloakScheme,
                options =>
                {
                    options.Audience = audience;
                    options.RequireHttpsMetadata = !isDevelopment;
                    options.MapInboundClaims = false;
                    options.TokenValidationParameters.RoleClaimType = "role";
                });
        }

        builder.Services.AddSingleton<IAuthorizationHandler, PermissionAuthorizationHandler>();

        return builder;
    }

    private static void ConfigureAuthJwt(
        JwtBearerOptions options,
        IConfiguration configuration,
        string issuer,
        string audience)
    {
        var secret = configuration["Jwt:SecretKey"] ?? DevelopmentSecretKey;

        options.MapInboundClaims = false;
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = issuer,
            ValidateAudience = true,
            ValidAudience = audience,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(secret)),
            ValidateLifetime = true,
            ClockSkew = TimeSpan.FromSeconds(30),
            NameClaimType = "unique_name",
            RoleClaimType = "role"
        };
    }

    private static void ConfigureIdentityServer(
        JwtBearerOptions options,
        string authority,
        string audience,
        bool isDevelopment)
    {
        options.Authority = authority;
        options.Audience = audience;
        options.RequireHttpsMetadata = !isDevelopment;
        options.MapInboundClaims = false;
        options.TokenValidationParameters.RoleClaimType = "role";
    }

    private static string SelectScheme(HttpContext context, string authIssuer, bool useKeycloak)
    {
        var header = context.Request.Headers.Authorization.ToString();
        if (!header.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
            return PlatformAuthenticationDefaults.AuthJwtScheme;

        var token = header["Bearer ".Length..].Trim();
        var issuer = ReadIssuer(token);

        if (string.Equals(issuer, authIssuer, StringComparison.Ordinal))
            return PlatformAuthenticationDefaults.AuthJwtScheme;

        if (useKeycloak && issuer?.Contains("/realms/", StringComparison.Ordinal) == true)
            return PlatformAuthenticationDefaults.KeycloakScheme;

        return PlatformAuthenticationDefaults.IdentityServerScheme;
    }

    private static string? ReadIssuer(string token)
    {
        var parts = token.Split('.');
        if (parts.Length < 2)
            return null;

        try
        {
            var payload = WebEncoders.Base64UrlDecode(parts[1]);
            using var document = JsonDocument.Parse(payload);
            return document.RootElement.TryGetProperty("iss", out var issuer)
                ? issuer.GetString()
                : null;
        }
        catch (FormatException)
        {
            return null;
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
