using Microsoft.AspNetCore.Authorization;

namespace Platform.Authorization;

public sealed class PermissionRequirement(string permission) : IAuthorizationRequirement
{
    public string Permission { get; } = permission;
}
