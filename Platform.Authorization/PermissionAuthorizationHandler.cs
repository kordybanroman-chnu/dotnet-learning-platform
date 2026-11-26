using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;

namespace Platform.Authorization;

public sealed class PermissionAuthorizationHandler : AuthorizationHandler<PermissionRequirement>
{
    protected override Task HandleRequirementAsync(
        AuthorizationHandlerContext context,
        PermissionRequirement requirement)
    {
        if (context.User.Identity?.IsAuthenticated != true)
            return Task.CompletedTask;

        var authorizationClaim = context.User.FindFirst("authorization");
        if (authorizationClaim is not null)
        {
            if (HasTokenPermission(authorizationClaim.Value, requirement.Permission))
                context.Succeed(requirement);
            return Task.CompletedTask;
        }

        var scopeClaims = context.User.FindAll("scope").ToList();
        if (scopeClaims.Count > 0)
        {
            if (HasScope(scopeClaims, requirement.Permission))
                context.Succeed(requirement);
            return Task.CompletedTask;
        }

        if (HasAuthFallback(context.User, requirement.Permission))
            context.Succeed(requirement);

        return Task.CompletedTask;
    }

    private static bool HasTokenPermission(string rawClaim, string permission)
    {
        try
        {
            using var document = JsonDocument.Parse(rawClaim);
            return HasPermission(document.RootElement, permission);
        }
        catch (JsonException)
        {
            return false;
        }
    }

    private static bool HasPermission(JsonElement element, string permission)
    {
        if (element.ValueKind == JsonValueKind.String)
        {
            var inner = element.GetString();
            if (string.IsNullOrWhiteSpace(inner))
                return false;

            try
            {
                using var document = JsonDocument.Parse(inner);
                return HasPermission(document.RootElement, permission);
            }
            catch (JsonException)
            {
                return false;
            }
        }

        if (element.ValueKind != JsonValueKind.Object ||
            !element.TryGetProperty("permissions", out var permissions) ||
            permissions.ValueKind != JsonValueKind.Array)
            return false;

        foreach (var entry in permissions.EnumerateArray())
        {
            if (!entry.TryGetProperty("scopes", out var scopes) ||
                scopes.ValueKind != JsonValueKind.Array)
                continue;

            foreach (var scope in scopes.EnumerateArray())
            {
                if (string.Equals(scope.GetString(), permission, StringComparison.Ordinal))
                    return true;
            }
        }

        return false;
    }

    private static bool HasScope(IEnumerable<Claim> scopeClaims, string permission)
    {
        foreach (var claim in scopeClaims)
        {
            var scopes = claim.Value.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (scopes.Contains(permission, StringComparer.Ordinal))
                return true;
        }

        return false;
    }

    private static bool HasAuthFallback(ClaimsPrincipal user, string permission)
    {
        var issuer = user.FindFirst("iss")?.Value;
        if (!string.Equals(issuer, PlatformAuthenticationDefaults.DefaultAuthIssuer, StringComparison.Ordinal))
            return false;

        if (!IsAdminOnly(permission))
            return true;

        return user.HasClaim("role", "Admin") || user.HasClaim(ClaimTypes.Role, "Admin");
    }

    private static bool IsAdminOnly(string permission) =>
        permission is PlatformPermissions.EnrollmentsDelete
            or PlatformPermissions.EnrollmentsUpdate
            or PlatformPermissions.EnrollmentsApprove
            or PlatformPermissions.CatalogCreate
            or PlatformPermissions.CatalogUpdate
            or PlatformPermissions.CatalogDelete
            or PlatformPermissions.CatalogPublish
            or PlatformPermissions.PaymentsRead
            or PlatformPermissions.PaymentsProcess
            or PlatformPermissions.PaymentsRefund;
}
