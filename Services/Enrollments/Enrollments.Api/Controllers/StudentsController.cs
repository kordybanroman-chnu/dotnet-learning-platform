using Enrollments.Bll;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Platform.Authorization;

namespace Enrollments.Api.Controllers;

[ApiController]
[Route("api/students")]
[Authorize]
public sealed class StudentsController(IStudentService students) : ControllerBase
{
    [HttpGet]
    [Authorize(Policy = "enrollments:read")]
    [RequirePermission(PlatformPermissions.EnrollmentsRead)]
    public async Task<ActionResult<IReadOnlyList<StudentDto>>> GetAll(CancellationToken ct)
        => Ok(await students.GetAllAsync(ct));

    [HttpGet("{id:long}")]
    [Authorize(Policy = "enrollments:read")]
    [RequirePermission(PlatformPermissions.EnrollmentsRead)]
    public async Task<ActionResult<StudentDto>> GetById(long id, CancellationToken ct)
        => Ok(await students.GetByIdAsync(id, ct));

    [HttpPost]
    [Authorize(Policy = "enrollments:create")]
    [RequirePermission(PlatformPermissions.EnrollmentsCreate)]
    public async Task<ActionResult<StudentDto>> Create(CreateStudentDto input, CancellationToken ct)
    {
        var created = await students.CreateAsync(input, ct);
        return CreatedAtAction(nameof(GetById), new { id = created.Id }, created);
    }

    [HttpDelete("{id:long}")]
    [Authorize(Policy = "enrollments:delete")]
    [RequirePermission(PlatformPermissions.EnrollmentsDelete)]
    public async Task<IActionResult> Delete(long id, CancellationToken ct)
    {
        await students.DeleteAsync(id, ct);
        return NoContent();
    }
}
