using System.ComponentModel.DataAnnotations;

namespace Auth.Api.Contracts;

public sealed class RegisterRequest
{
    [Required, MaxLength(64)]
    public string UserName { get; set; } = "";

    [Required, EmailAddress, MaxLength(256)]
    public string Email { get; set; } = "";

    [Required, MinLength(8), MaxLength(128)]
    public string Password { get; set; } = "";

    [MaxLength(128)]
    public string? FullName { get; set; }
}

public sealed class LoginRequest
{
    [Required]
    public string UserName { get; set; } = "";

    [Required]
    public string Password { get; set; } = "";
}

public sealed class VerifyEmailRequest
{
    [Required, EmailAddress]
    public string Email { get; set; } = "";

    [Required]
    public string Token { get; set; } = "";
}

public sealed class ResendVerificationRequest
{
    [Required, EmailAddress]
    public string Email { get; set; } = "";
}

public sealed class ForgotPasswordRequest
{
    [Required, EmailAddress]
    public string Email { get; set; } = "";
}

public sealed class ResetPasswordRequest
{
    [Required, EmailAddress]
    public string Email { get; set; } = "";

    [Required]
    public string Token { get; set; } = "";

    [Required, MinLength(8), MaxLength(128)]
    public string NewPassword { get; set; } = "";
}

public sealed class ChangePasswordRequest
{
    [Required]
    public string CurrentPassword { get; set; } = "";

    [Required, MinLength(8), MaxLength(128)]
    public string NewPassword { get; set; } = "";
}

public sealed class UpdateProfileRequest
{
    [Required, MaxLength(128)]
    public string FullName { get; set; } = "";

    [Required, EmailAddress, MaxLength(256)]
    public string Email { get; set; } = "";
}

public sealed class AssignRoleRequest
{
    [Required]
    public string Role { get; set; } = "";
}

public sealed record AuthResponse(string AccessToken, DateTime ExpiresAt, string TokenType);

public sealed record UserDto(
    string Id,
    string UserName,
    string Email,
    string FullName,
    bool EmailConfirmed,
    DateTime CreatedAt,
    DateTime? LastLoginAt);

public sealed record RefreshTokenDto(
    long Id,
    DateTime CreatedAt,
    DateTime ExpiresAt,
    DateTime? RevokedAt,
    string? CreatedByIp,
    string? UserAgent);
