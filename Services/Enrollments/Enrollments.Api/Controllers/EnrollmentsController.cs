using System.Diagnostics;
using System.Security.Claims;
using Enrollments.Api.Metrics;
using Enrollments.Bll;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Platform.Authorization;

namespace Enrollments.Api.Controllers;

[ApiController]
[Route("api/enrollments")]
[Authorize]
public sealed class EnrollmentsController(
    IEnrollmentService enrollments,
    IStudentService students,
    EnrollmentMetrics metrics) : ControllerBase
{
    [HttpGet("{id:long}")]
    [Authorize(Policy = "enrollments:read")]
    [RequirePermission(PlatformPermissions.EnrollmentsRead)]
    public async Task<ActionResult<EnrollmentDto>> GetById(long id, CancellationToken ct)
        => Ok(await enrollments.GetByIdAsync(id, ct));

    [HttpGet]
    [Authorize(Policy = "enrollments:read")]
    [RequirePermission(PlatformPermissions.EnrollmentsRead)]
    public async Task<ActionResult<IReadOnlyList<EnrollmentDto>>> GetByStudent(
        [FromQuery] long studentId, CancellationToken ct)
        => Ok(await enrollments.GetByStudentAsync(studentId, ct));

    [HttpGet("mine")]
    [Authorize(Policy = "enrollments:read")]
    [RequirePermission(PlatformPermissions.EnrollmentsRead)]
    public async Task<ActionResult<IReadOnlyList<EnrollmentDto>>> GetMine(CancellationToken ct)
    {
        var email = User.FindFirstValue("email")
            ?? User.FindFirstValue(ClaimTypes.Email);

        if (string.IsNullOrWhiteSpace(email))
            return Forbid();

        var allStudents = await students.GetAllAsync(ct);
        var student = allStudents.FirstOrDefault(x =>
            string.Equals(x.Email, email, StringComparison.OrdinalIgnoreCase));

        if (student is null)
            return NotFound();

        return Ok(await enrollments.GetByStudentAsync(student.Id, ct));
    }

    [HttpPut("{id:long}")]
    [Authorize(Policy = "enrollments:update")]
    [RequirePermission(PlatformPermissions.EnrollmentsUpdate)]
    public async Task<IActionResult> Update(long id, UpdateEnrollmentDto input, CancellationToken ct)
    {
        await enrollments.UpdateAsync(id, input, ct);
        return NoContent();
    }

    [HttpDelete("{id:long}")]
    [Authorize(Policy = "enrollments:delete")]
    [RequirePermission(PlatformPermissions.EnrollmentsDelete)]
    public async Task<IActionResult> Delete(long id, CancellationToken ct)
    {
        await enrollments.CancelAsync(id, ct);
        return NoContent();
    }

    [HttpPost]
    [Authorize(Policy = "enrollments:create")]
    [RequirePermission(PlatformPermissions.EnrollmentsCreate)]
    public async Task<ActionResult<EnrollmentDto>> Create(CreateEnrollmentDto input, CancellationToken ct)
    {
        var stopwatch = Stopwatch.StartNew();
        var success = false;
        try
        {
            var created = await enrollments.CreateAsync(input, ct);
            metrics.Created(created.Status);
            success = true;
            return CreatedAtAction(nameof(GetById), new { id = created.Id }, created);
        }
        finally
        {
            metrics.RecordDuration("create", success, stopwatch.Elapsed.TotalMilliseconds);
        }
    }

    [HttpPost("{id:long}/confirm")]
    [Authorize(Policy = "enrollments:approve")]
    [RequirePermission(PlatformPermissions.EnrollmentsApprove)]
    public async Task<IActionResult> Confirm(long id, CancellationToken ct)
    {
        var stopwatch = Stopwatch.StartNew();
        var success = false;
        try
        {
            await enrollments.ConfirmAsync(id, ct);
            metrics.Confirmed();
            success = true;
            return NoContent();
        }
        finally
        {
            metrics.RecordDuration("confirm", success, stopwatch.Elapsed.TotalMilliseconds);
        }
    }

    [HttpPost("{id:long}/cancel")]
    [Authorize(Policy = "enrollments:delete")]
    [RequirePermission(PlatformPermissions.EnrollmentsDelete)]
    public async Task<IActionResult> Cancel(long id, CancellationToken ct)
    {
        var stopwatch = Stopwatch.StartNew();
        var success = false;
        try
        {
            await enrollments.CancelAsync(id, ct);
            metrics.Cancelled();
            success = true;
            return NoContent();
        }
        finally
        {
            metrics.RecordDuration("cancel", success, stopwatch.Elapsed.TotalMilliseconds);
        }
    }
}
