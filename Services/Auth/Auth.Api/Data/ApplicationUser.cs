using Microsoft.AspNetCore.Identity;

namespace Auth.Api.Data;

public sealed class ApplicationUser : IdentityUser
{
    public string FullName { get; set; } = "";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? LastLoginAt { get; set; }
}
