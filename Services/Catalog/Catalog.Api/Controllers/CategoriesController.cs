using Catalog.Bll;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Platform.Authorization;

namespace Catalog.Api.Controllers;

[ApiController]
[Route("api/categories")]
[Authorize]
public sealed class CategoriesController(
    ICategoryService categories,
    ICourseService courses) : ControllerBase
{
    [HttpGet]
    [Authorize(Policy = "catalog:read")]
    [RequirePermission(PlatformPermissions.CatalogRead)]
    public async Task<ActionResult<IReadOnlyList<CategoryDto>>> GetAll(CancellationToken ct)
        => Ok(await categories.GetAllAsync(ct));

    [HttpGet("{id:long}")]
    [Authorize(Policy = "catalog:read")]
    [RequirePermission(PlatformPermissions.CatalogRead)]
    public async Task<ActionResult<CategoryWithCoursesDto>> GetById(long id, CancellationToken ct)
        => Ok(await categories.GetByIdAsync(id, ct));

    [HttpGet("{slug}/recent-courses")]
    [Authorize(Policy = "catalog:read")]
    [RequirePermission(PlatformPermissions.CatalogRead)]
    public async Task<ActionResult<IReadOnlyList<CourseShortDto>>> GetRecentCourses(
        string slug, [FromQuery] DateTime? since, CancellationToken ct)
        => Ok(await courses.GetRecentlyAddedAsync(
            slug, since ?? DateTime.UtcNow.AddYears(-1), ct));
}
