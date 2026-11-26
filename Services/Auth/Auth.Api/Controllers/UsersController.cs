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
[Route("users")]
[Authorize]
public sealed class UsersController(
    UserManager<ApplicationUser> userManager,
    RoleManager<IdentityRole> roleManager,
    IRefreshTokenService refreshTokenService,
    IEmailSender emailSender) : ControllerBase
{
    [HttpGet]
    [Authorize(Roles = "Admin")]
    public ActionResult<IReadOnlyList<UserDto>> GetAll()
    {
        var users = userManager.Users
            .OrderBy(x => x.UserName)
            .ToList()
            .Select(ToDto)
            .ToList();

        return Ok(users);
    }

    [HttpGet("{id}")]
    public async Task<ActionResult<UserDto>> GetById(string id)
    {
        if (!IsOwnerOrAdmin(id))
            return Forbid();

        var user = await userManager.FindByIdAsync(id);
        return user is null ? NotFound() : Ok(ToDto(user));
    }

    [HttpPut("{id}")]
    public async Task<ActionResult<UserDto>> Update(string id, UpdateProfileRequest request, CancellationToken ct)
    {
        if (!IsOwnerOrAdmin(id))
            return Forbid();

        var user = await userManager.FindByIdAsync(id);
        if (user is null)
            return NotFound();

        var emailChanged = !string.Equals(user.Email, request.Email, StringComparison.OrdinalIgnoreCase);
        if (emailChanged)
        {
            var emailResult = await userManager.SetEmailAsync(user, request.Email);
            if (!emailResult.Succeeded)
                return IdentityProblem(emailResult);

            user.EmailConfirmed = false;
            await userManager.UpdateAsync(user);
            await SendConfirmationAsync(user, ct);
        }

        user.FullName = request.FullName;
        var result = await userManager.UpdateAsync(user);
        if (!result.Succeeded)
            return IdentityProblem(result);

        return Ok(ToDto(user));
    }

    [HttpDelete("{id}")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Delete(string id)
    {
        var user = await userManager.FindByIdAsync(id);
        if (user is null)
            return NotFound();

        var result = await userManager.DeleteAsync(user);
        return result.Succeeded ? NoContent() : IdentityProblem(result);
    }

    [HttpGet("{id}/refresh-tokens")]
    public async Task<ActionResult<IReadOnlyList<RefreshTokenDto>>> GetRefreshTokens(
        string id,
        CancellationToken ct)
    {
        if (!IsOwnerOrAdmin(id))
            return Forbid();

        var user = await userManager.FindByIdAsync(id);
        if (user is null)
            return NotFound();

        var tokens = await refreshTokenService.GetHistoryAsync(id, ct);
        return Ok(tokens
            .Select(x => new RefreshTokenDto(
                x.Id,
                x.CreatedAt,
                x.ExpiresAt,
                x.RevokedAt,
                x.CreatedByIp,
                x.UserAgent))
            .ToList());
    }

    [HttpGet("{id}/roles")]
    public async Task<ActionResult<IReadOnlyList<string>>> GetRoles(string id)
    {
        var user = await userManager.FindByIdAsync(id);
        return user is null ? NotFound() : Ok(await userManager.GetRolesAsync(user));
    }

    [HttpPost("{id}/roles")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> AssignRole(string id, AssignRoleRequest request)
    {
        var user = await userManager.FindByIdAsync(id);
        if (user is null)
            return NotFound();

        if (!await roleManager.RoleExistsAsync(request.Role))
            return BadRequest(new ProblemDetails { Title = "Unknown role", Detail = $"Role '{request.Role}' does not exist." });

        var result = await userManager.AddToRoleAsync(user, request.Role);
        return result.Succeeded ? NoContent() : IdentityProblem(result);
    }

    [HttpDelete("{id}/roles/{role}")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> RemoveRole(string id, string role)
    {
        var user = await userManager.FindByIdAsync(id);
        if (user is null)
            return NotFound();

        var result = await userManager.RemoveFromRoleAsync(user, role);
        return result.Succeeded ? NoContent() : IdentityProblem(result);
    }

    private bool IsOwnerOrAdmin(string id) =>
        User.IsInRole("Admin") ||
        string.Equals(
            User.FindFirstValue(JwtRegisteredClaimNames.Sub)
                ?? User.FindFirstValue(ClaimTypes.NameIdentifier),
            id,
            StringComparison.Ordinal);

    private async Task SendConfirmationAsync(ApplicationUser user, CancellationToken ct)
    {
        var token = await userManager.GenerateEmailConfirmationTokenAsync(user);
        var link =
            $"{Request.Scheme}://{Request.Host}/auth/verify-email?email={WebUtility.UrlEncode(user.Email!)}&token={WebUtility.UrlEncode(token)}";
        await emailSender.SendConfirmationAsync(user.Email!, link, ct);
    }

    private ActionResult IdentityProblem(IdentityResult result)
    {
        foreach (var error in result.Errors)
            ModelState.AddModelError(error.Code, error.Description);

        return ValidationProblem(ModelState);
    }

    private static UserDto ToDto(ApplicationUser user) =>
        new(
            user.Id,
            user.UserName ?? "",
            user.Email ?? "",
            user.FullName,
            user.EmailConfirmed,
            user.CreatedAt,
            user.LastLoginAt);
}
