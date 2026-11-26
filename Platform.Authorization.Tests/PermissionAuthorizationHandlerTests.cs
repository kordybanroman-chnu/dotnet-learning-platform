using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;

namespace Platform.Authorization.Tests;

public sealed class PermissionAuthorizationHandlerTests
{
    private readonly PermissionAuthorizationHandler _handler = new();

    [Fact]
    public async Task KeycloakPermission_GrantsExactScope()
    {
        var principal = Principal(new Claim(
            "authorization",
            """{"permissions":[{"rsname":"enrollments-api","scopes":["enrollments:read","enrollments:update"]}]}"""));

        Assert.True(await AuthorizeAsync(principal, PlatformPermissions.EnrollmentsRead));
    }

    [Fact]
    public async Task KeycloakPermission_SerializedAsString_GrantsExactScope()
    {
        var inner = """{"permissions":[{"scopes":["catalog:read"]}]}""";
        var serialized = System.Text.Json.JsonSerializer.Serialize(inner);
        var principal = Principal(new Claim("authorization", serialized));

        Assert.True(await AuthorizeAsync(principal, PlatformPermissions.CatalogRead));
    }

    [Fact]
    public async Task KeycloakPermission_DoesNotFallBackToRole()
    {
        var principal = Principal(
            new Claim("authorization", """{"permissions":[]}"""),
            new Claim(ClaimTypes.Role, "Admin"));

        Assert.False(await AuthorizeAsync(principal, PlatformPermissions.EnrollmentsDelete));
    }

    [Fact]
    public async Task IdentityServerScope_GrantsExactScope()
    {
        var principal = Principal(new Claim("scope", "openid profile enrollments:read"));

        Assert.True(await AuthorizeAsync(principal, PlatformPermissions.EnrollmentsRead));
        Assert.False(await AuthorizeAsync(principal, PlatformPermissions.EnrollmentsDelete));
    }

    [Fact]
    public async Task AuthToken_AllowsReadForUser()
    {
        var principal = Principal(
            new Claim("iss", PlatformAuthenticationDefaults.DefaultAuthIssuer),
            new Claim(ClaimTypes.Role, "User"));

        Assert.True(await AuthorizeAsync(principal, PlatformPermissions.CatalogRead));
    }

    [Fact]
    public async Task AuthToken_DeniesDeleteForUser()
    {
        var principal = Principal(
            new Claim("iss", PlatformAuthenticationDefaults.DefaultAuthIssuer),
            new Claim(ClaimTypes.Role, "User"));

        Assert.False(await AuthorizeAsync(principal, PlatformPermissions.CatalogDelete));
    }

    [Fact]
    public async Task AuthToken_DeniesUpdateForUser()
    {
        var principal = Principal(
            new Claim("iss", PlatformAuthenticationDefaults.DefaultAuthIssuer),
            new Claim(ClaimTypes.Role, "User"));

        Assert.False(await AuthorizeAsync(principal, PlatformPermissions.EnrollmentsUpdate));
    }

    [Fact]
    public async Task AuthToken_AllowsDeleteForAdmin()
    {
        var principal = Principal(
            new Claim("iss", PlatformAuthenticationDefaults.DefaultAuthIssuer),
            new Claim(ClaimTypes.Role, "Admin"));

        Assert.True(await AuthorizeAsync(principal, PlatformPermissions.CatalogDelete));
    }

    [Fact]
    public async Task AuthToken_AllowsDeleteForAdminRoleClaim()
    {
        var principal = Principal(
            new Claim("iss", PlatformAuthenticationDefaults.DefaultAuthIssuer),
            new Claim("role", "Admin"));

        Assert.True(await AuthorizeAsync(principal, PlatformPermissions.CatalogDelete));
    }

    [Fact]
    public async Task MalformedAuthorizationClaim_DeniesWithoutThrowing()
    {
        var principal = Principal(new Claim("authorization", "{\"permissions\":"));

        Assert.False(await AuthorizeAsync(principal, PlatformPermissions.EnrollmentsRead));
    }

    private async Task<bool> AuthorizeAsync(ClaimsPrincipal principal, string permission)
    {
        var requirement = new PermissionRequirement(permission);
        var context = new AuthorizationHandlerContext([requirement], principal, new object());

        await _handler.HandleAsync(context);

        return context.HasSucceeded;
    }

    private static ClaimsPrincipal Principal(params Claim[] claims) =>
        new(new ClaimsIdentity(claims, "Test", "unique_name", ClaimTypes.Role));
}
