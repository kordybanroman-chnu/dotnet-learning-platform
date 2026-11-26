using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Security.Claims;
using Auth.Api.Contracts;
using Auth.Api.Data;
using Auth.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;

namespace Auth.Api.Controllers;

[ApiController]
[Route("auth")]
public sealed class AuthController(
    UserManager<ApplicationUser> userManager,
    SignInManager<ApplicationUser> signInManager,
    IJwtTokenService jwtTokenService,
    IRefreshTokenService refreshTokenService,
    IEmailSender emailSender,
    ILogger<AuthController> logger) : ControllerBase
{
    private const string RefreshCookie = "refreshToken";

    [HttpPost("register")]
    [AllowAnonymous]
    public async Task<IActionResult> Register(RegisterRequest request, CancellationToken ct)
    {
        var existing = await userManager.FindByNameAsync(request.UserName)
            ?? await userManager.FindByEmailAsync(request.Email);
        if (existing is not null)
            return Conflict(CreateProblem(409, "User already exists", "A user with this username or email already exists."));

        var user = new ApplicationUser
        {
            UserName = request.UserName,
            Email = request.Email,
            FullName = string.IsNullOrWhiteSpace(request.FullName) ? request.UserName : request.FullName,
            EmailConfirmed = false,
            CreatedAt = DateTime.UtcNow
        };

        var result = await userManager.CreateAsync(user, request.Password);
        if (!result.Succeeded)
            return IdentityProblem(result);

        await userManager.AddToRoleAsync(user, "User");
        await SendConfirmationAsync(user, ct);

        return Created($"/users/{user.Id}", new { user.Id, user.UserName, user.Email });
    }

    [HttpPost("login")]
    [AllowAnonymous]
    public async Task<IActionResult> Login(LoginRequest request, CancellationToken ct)
    {
        var user = await userManager.FindByNameAsync(request.UserName)
            ?? await userManager.FindByEmailAsync(request.UserName);

        if (user is null)
            return Unauthorized(CreateProblem(401, "Invalid credentials", "Username or password is incorrect."));

        if (!user.EmailConfirmed)
            return StatusCode(
                StatusCodes.Status403Forbidden,
                CreateProblem(403, "Email is not confirmed", "Confirm the email before signing in."));

        var signIn = await signInManager.CheckPasswordSignInAsync(user, request.Password, lockoutOnFailure: true);
        if (signIn.IsLockedOut)
            return StatusCode(
                StatusCodes.Status423Locked,
                CreateProblem(423, "Account is locked", "Too many failed sign-in attempts. Try again later."));

        if (!signIn.Succeeded)
            return Unauthorized(CreateProblem(401, "Invalid credentials", "Username or password is incorrect."));

        user.LastLoginAt = DateTime.UtcNow;
        await userManager.UpdateAsync(user);

        var refreshToken = await refreshTokenService.IssueAsync(
            user.Id,
            HttpContext.Connection.RemoteIpAddress?.ToString(),
            Request.Headers.UserAgent.ToString(),
            ct);

        SetRefreshCookie(refreshToken.RawToken, refreshToken.ExpiresAt);
        return Ok(await CreateAuthResponseAsync(user));
    }

    [HttpPost("refresh-token")]
    [AllowAnonymous]
    public async Task<IActionResult> RefreshToken(CancellationToken ct)
    {
        var rawToken = Request.Cookies[RefreshCookie];
        if (string.IsNullOrWhiteSpace(rawToken))
            return Unauthorized(CreateProblem(401, "Missing refresh token", "The refresh token cookie is missing."));

        var rotated = await refreshTokenService.RotateAsync(
            rawToken,
            HttpContext.Connection.RemoteIpAddress?.ToString(),
            Request.Headers.UserAgent.ToString(),
            ct);

        if (rotated is null)
        {
            ClearRefreshCookie();
            logger.LogWarning("Rejected refresh token rotation for an inactive token.");
            return Unauthorized(CreateProblem(401, "Invalid refresh token", "The refresh token is expired or revoked."));
        }

        var user = await userManager.FindByIdAsync(rotated.UserId);
        if (user is null)
        {
            ClearRefreshCookie();
            return Unauthorized(CreateProblem(401, "Invalid refresh token", "The refresh token owner no longer exists."));
        }

        SetRefreshCookie(rotated.RawToken, rotated.ExpiresAt);
        return Ok(await CreateAuthResponseAsync(user));
    }

    [HttpPost("revoke-token")]
    [Authorize]
    public async Task<IActionResult> RevokeToken(CancellationToken ct)
    {
        var rawToken = Request.Cookies[RefreshCookie];
        if (!string.IsNullOrWhiteSpace(rawToken))
            await refreshTokenService.RevokeAsync(rawToken, ct);

        ClearRefreshCookie();
        return NoContent();
    }

    [HttpPost("logout")]
    [Authorize]
    public async Task<IActionResult> Logout(CancellationToken ct)
    {
        var rawToken = Request.Cookies[RefreshCookie];
        if (!string.IsNullOrWhiteSpace(rawToken))
            await refreshTokenService.RevokeAsync(rawToken, ct);

        ClearRefreshCookie();
        return NoContent();
    }

    [HttpPost("verify-email")]
    [AllowAnonymous]
    public async Task<IActionResult> VerifyEmail(VerifyEmailRequest request)
    {
        var user = await userManager.FindByEmailAsync(request.Email);
        if (user is null)
            return BadRequest(CreateProblem(400, "Invalid verification request", "The verification token is invalid."));

        if (user.EmailConfirmed)
            return BadRequest(CreateProblem(400, "Email already confirmed", "The verification token has already been used."));

        var token = WebUtility.UrlDecode(request.Token);
        var result = await userManager.ConfirmEmailAsync(user, token);
        if (!result.Succeeded)
            return BadRequest(CreateProblem(400, "Invalid verification request", "The verification token is invalid or expired."));

        return NoContent();
    }

    [HttpPost("resend-verification")]
    [AllowAnonymous]
    public async Task<IActionResult> ResendVerification(ResendVerificationRequest request, CancellationToken ct)
    {
        var user = await userManager.FindByEmailAsync(request.Email);
        if (user is not null && !user.EmailConfirmed)
            await SendConfirmationAsync(user, ct);

        return Accepted();
    }

    [HttpPost("forgot-password")]
    [AllowAnonymous]
    public async Task<IActionResult> ForgotPassword(ForgotPasswordRequest request, CancellationToken ct)
    {
        var user = await userManager.FindByEmailAsync(request.Email);
        if (user is null)
            return Accepted();

        var token = await userManager.GeneratePasswordResetTokenAsync(user);
        var link = BuildLink("/auth/reset-password", user.Email!, token);
        await emailSender.SendPasswordResetAsync(user.Email!, link, ct);

        return Accepted();
    }

    [HttpPost("reset-password")]
    [AllowAnonymous]
    public async Task<IActionResult> ResetPassword(ResetPasswordRequest request, CancellationToken ct)
    {
        var user = await userManager.FindByEmailAsync(request.Email);
        if (user is null)
            return BadRequest(CreateProblem(400, "Invalid password reset request", "The reset token is invalid."));

        var token = WebUtility.UrlDecode(request.Token);
        var result = await userManager.ResetPasswordAsync(user, token, request.NewPassword);
        if (!result.Succeeded)
            return IdentityProblem(result);

        await refreshTokenService.RevokeAllAsync(user.Id, ct);
        ClearRefreshCookie();
        return NoContent();
    }

    [HttpPost("change-password")]
    [Authorize]
    public async Task<IActionResult> ChangePassword(ChangePasswordRequest request, CancellationToken ct)
    {
        var user = await userManager.FindByIdAsync(CurrentUserId ?? "");
        if (user is null)
            return Unauthorized();

        var result = await userManager.ChangePasswordAsync(user, request.CurrentPassword, request.NewPassword);
        if (!result.Succeeded)
            return IdentityProblem(result);

        await refreshTokenService.RevokeAllAsync(user.Id, ct);
        ClearRefreshCookie();
        return NoContent();
    }

    private async Task<AuthResponse> CreateAuthResponseAsync(ApplicationUser user)
    {
        var roles = await userManager.GetRolesAsync(user);
        var accessToken = jwtTokenService.GenerateAccessToken(user, roles.ToList());
        return new AuthResponse(accessToken.Token, accessToken.ExpiresAt, "Bearer");
    }

    private async Task SendConfirmationAsync(ApplicationUser user, CancellationToken ct)
    {
        var token = await userManager.GenerateEmailConfirmationTokenAsync(user);
        var link = BuildLink("/auth/verify-email", user.Email!, token);
        await emailSender.SendConfirmationAsync(user.Email!, link, ct);
    }

    private string BuildLink(string path, string email, string token) =>
        $"{Request.Scheme}://{Request.Host}{path}?email={WebUtility.UrlEncode(email)}&token={WebUtility.UrlEncode(token)}";

    private string? CurrentUserId =>
        User.FindFirstValue(JwtRegisteredClaimNames.Sub)
        ?? User.FindFirstValue(ClaimTypes.NameIdentifier);

    private void SetRefreshCookie(string token, DateTime expiresAt) =>
        Response.Cookies.Append(RefreshCookie, token, new CookieOptions
        {
            HttpOnly = true,
            Secure = Request.IsHttps,
            SameSite = SameSiteMode.Strict,
            Path = "/auth",
            Expires = expiresAt
        });

    private void ClearRefreshCookie() =>
        Response.Cookies.Delete(RefreshCookie, new CookieOptions
        {
            HttpOnly = true,
            Secure = Request.IsHttps,
            SameSite = SameSiteMode.Strict,
            Path = "/auth"
        });

    private static ProblemDetails CreateProblem(int status, string title, string detail) =>
        new() { Status = status, Title = title, Detail = detail };

    private ActionResult IdentityProblem(IdentityResult result)
    {
        foreach (var error in result.Errors)
            ModelState.AddModelError(error.Code, error.Description);

        return ValidationProblem(ModelState);
    }
}
