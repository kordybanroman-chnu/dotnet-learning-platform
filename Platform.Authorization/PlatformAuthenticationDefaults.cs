namespace Platform.Authorization;

public static class PlatformAuthenticationDefaults
{
    public const string PolicyScheme = "PlatformJwt";
    public const string AuthJwtScheme = "AuthJwt";
    public const string IdentityServerScheme = "IdentityServer";
    public const string KeycloakScheme = "Keycloak";
    public const string KeycloakServiceName = "keycloak";
    public const string KeycloakRealm = "DevRealmDrivers";
    public const string DefaultAuthIssuer = "platform-auth";
    public const string DefaultAuthAudience = "platform-api";
}
