using Enrollments.Bll;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Platform.Authorization;

namespace Enrollments.Api.Controllers;

[ApiController]
[Route("api/courses")]
[Authorize]
public sealed class CoursesController(ICourseService courses) : ControllerBase
{
    [HttpGet]
    [Authorize(Policy = "enrollments:read")]
    [RequirePermission(PlatformPermissions.EnrollmentsRead)]
    public async Task<ActionResult<IReadOnlyList<CourseDto>>> GetAll(CancellationToken ct)
        => Ok(await courses.GetAllAsync(ct));

    [HttpGet("{id:long}")]
    [Authorize(Policy = "enrollments:read")]
    [RequirePermission(PlatformPermissions.EnrollmentsRead)]
    public async Task<ActionResult<CourseDto>> GetById(long id, CancellationToken ct)
        => Ok(await courses.GetByIdAsync(id, ct));
}
