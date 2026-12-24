using LibraryManagementSystem.Data;
using LibraryManagementSystem.DTOs;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace LibraryManagementSystem.ApiControllers;

[ApiController]
[Route("api/roles")]
[Authorize(Roles = "Admin")]
public class RolesApiController : ControllerBase
{
    private readonly ApplicationDbContext _dbContext;

    public RolesApiController(ApplicationDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    [HttpGet]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<RoleDto>>>> GetAll()
    {
        var roleRecords = await _dbContext.Roles
            .AsNoTracking()
            .OrderBy(role => role.Name)
            .Select(role => new { role.Id, role.Name })
            .ToListAsync();
        var userCounts = await _dbContext.UserRoles
            .AsNoTracking()
            .GroupBy(userRole => userRole.RoleId)
            .Select(group => new { RoleId = group.Key, UserCount = group.Count() })
            .ToDictionaryAsync(group => group.RoleId, group => group.UserCount);
        var roles = roleRecords
            .Select(role => new RoleDto(
                role.Name ?? string.Empty,
                userCounts.GetValueOrDefault(role.Id)))
            .ToList();

        return Ok(new ApiResponse<IReadOnlyList<RoleDto>>(true, roles));
    }
}