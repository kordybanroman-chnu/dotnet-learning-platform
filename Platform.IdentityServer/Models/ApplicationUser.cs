using Microsoft.AspNetCore.Identity;

namespace Platform.IdentityServer.Models;

public sealed class ApplicationUser : IdentityUser
{
    public string FullName { get; set; } = "";
}
