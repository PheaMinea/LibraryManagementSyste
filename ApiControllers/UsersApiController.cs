using LibraryManagementSystem.Data;
using LibraryManagementSystem.DTOs;
using LibraryManagementSystem.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace LibraryManagementSystem.ApiControllers;

[ApiController]
[Route("api/users")]
[Authorize(Roles = "Admin")]
public class UsersApiController : ControllerBase
{
    private static readonly string[] LibraryRoles = ["Admin", "Librarian", "Staff"];
    private const string ProtectedAdminEmail = "admin@library.com";
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly RoleManager<ApplicationRole> _roleManager;

    public UsersApiController(UserManager<ApplicationUser> userManager, RoleManager<ApplicationRole> roleManager)
    {
        _userManager = userManager;
        _roleManager = roleManager;
    }

    [HttpGet]
    public async Task<ActionResult<PagedApiResponse<UserDto>>> GetAll(
        [FromQuery] string? search, [FromQuery] int page = 1, [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);
        var protectedAdminNormalizedEmail = _userManager.NormalizeEmail(ProtectedAdminEmail);
        var users = _userManager.Users.AsNoTracking()
            .Where(user => user.NormalizedEmail != protectedAdminNormalizedEmail);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            users = users.Where(user => user.Email!.Contains(term) || user.DisplayName!.Contains(term));
        }

        var total = await users.CountAsync(cancellationToken);
        var rows = await users.OrderBy(user => user.DisplayName).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(cancellationToken);
        var data = new List<UserDto>(rows.Count);
        foreach (var user in rows)
        {
            data.Add(await ToDtoAsync(user));
        }

        return Ok(new PagedApiResponse<UserDto>(true, data,
            new PageMetadata(page, pageSize, total, (int)Math.Ceiling(total / (double)pageSize))));
    }

    [HttpGet("{id}")]
    public async Task<ActionResult<ApiResponse<UserDto>>> GetById(string id)
    {
        var user = await _userManager.FindByIdAsync(id);
        return user is null || IsProtectedAdmin(user)
            ? NotFound(new ApiResponse<UserDto>(false, null, "User not found."))
            : Ok(new ApiResponse<UserDto>(true, await ToDtoAsync(user)));
    }

    [HttpPost]
    public async Task<ActionResult<ApiResponse<UserDto>>> Create(CreateUserDto input)
    {
        if (!await _roleManager.RoleExistsAsync(input.RoleName))
        {
            return BadRequest(new ApiResponse<object>(false, null, "Select one of the configured library roles."));
        }

        var user = new ApplicationUser
        {
            UserName = input.Email.Trim(),
            Email = input.Email.Trim(),
            EmailConfirmed = true,
            DisplayName = input.DisplayName.Trim(),
            LockoutEnabled = true
        };
        var created = await _userManager.CreateAsync(user, input.Password);
        if (!created.Succeeded)
        {
            return IdentityError(created.Errors);
        }

        var addedToRole = await _userManager.AddToRoleAsync(user, input.RoleName);
        if (!addedToRole.Succeeded)
        {
            await _userManager.DeleteAsync(user);
            return IdentityError(addedToRole.Errors);
        }

        return CreatedAtAction(nameof(GetById), new { id = user.Id }, new ApiResponse<UserDto>(true, await ToDtoAsync(user)));
    }

    [HttpPut("{id}")]
    public async Task<ActionResult<ApiResponse<UserDto>>> Update(string id, UpdateUserDto input)
    {
        var user = await _userManager.FindByIdAsync(id);
        if (user is null)
        {
            return NotFound(new ApiResponse<UserDto>(false, null, "User not found."));
        }

        if (IsProtectedAdmin(user))
        {
            return NotFound(new ApiResponse<UserDto>(false, null, "User not found."));
        }

        if (!LibraryRoles.Contains(input.RoleName) || !await _roleManager.RoleExistsAsync(input.RoleName))
        {
            return BadRequest(new ApiResponse<object>(false, null, "Select one of the configured library roles."));
        }

        var duplicateEmail = await _userManager.FindByEmailAsync(input.Email.Trim());
        if (duplicateEmail is not null && duplicateEmail.Id != id)
        {
            return Conflict(new ApiResponse<object>(false, null, "Another account already uses this email."));
        }

        var currentRoles = await _userManager.GetRolesAsync(user);
        if (currentRoles.Contains("Admin") && input.RoleName != "Admin" && !await AnotherActiveAdminExistsAsync(id))
        {
            return Conflict(new ApiResponse<object>(false, null, "The last active administrator cannot be demoted."));
        }

        user.DisplayName = input.DisplayName.Trim();
        user.Email = input.Email.Trim();
        user.UserName = input.Email.Trim();
        var updated = await _userManager.UpdateAsync(user);
        if (!updated.Succeeded)
        {
            return IdentityError(updated.Errors);
        }

        if (!currentRoles.SequenceEqual([input.RoleName], StringComparer.OrdinalIgnoreCase))
        {
            var removeResult = await _userManager.RemoveFromRolesAsync(user, currentRoles);
            if (!removeResult.Succeeded)
            {
                return IdentityError(removeResult.Errors);
            }

            var addResult = await _userManager.AddToRoleAsync(user, input.RoleName);
            if (!addResult.Succeeded)
            {
                return IdentityError(addResult.Errors);
            }
        }

        return Ok(new ApiResponse<UserDto>(true, await ToDtoAsync(user)));
    }

    [HttpPatch("{id}/status")]
    public async Task<ActionResult<ApiResponse<UserDto>>> SetStatus(string id, UserStatusDto input)
    {
        var user = await _userManager.FindByIdAsync(id);
        if (user is null)
        {
            return NotFound(new ApiResponse<UserDto>(false, null, "User not found."));
        }

        if (IsProtectedAdmin(user))
        {
            return NotFound(new ApiResponse<UserDto>(false, null, "User not found."));
        }

        if (!input.IsActive && user.Id == _userManager.GetUserId(User))
        {
            return Conflict(new ApiResponse<object>(false, null, "You cannot deactivate your own signed-in account."));
        }

        if (!input.IsActive && (await _userManager.IsInRoleAsync(user, "Admin")) && !await AnotherActiveAdminExistsAsync(id))
        {
            return Conflict(new ApiResponse<object>(false, null, "The last active administrator cannot be deactivated."));
        }

        user.LockoutEnabled = true;
        user.LockoutEnd = input.IsActive ? null : DateTimeOffset.UtcNow.AddYears(100);
        var result = await _userManager.UpdateAsync(user);
        return result.Succeeded
            ? Ok(new ApiResponse<UserDto>(true, await ToDtoAsync(user)))
            : IdentityError(result.Errors);
    }

    [HttpDelete("{id}")]
    public async Task<IActionResult> Deactivate(string id)
    {
        var user = await _userManager.FindByIdAsync(id);
        if (user is null)
        {
            return NotFound(new ApiResponse<object>(false, null, "User not found."));
        }

        if (IsProtectedAdmin(user))
        {
            return NotFound(new ApiResponse<object>(false, null, "User not found."));
        }

        var result = await SetStatus(id, new UserStatusDto { IsActive = false });
        return result.Result ?? Ok(result.Value);
    }

    private async Task<bool> AnotherActiveAdminExistsAsync(string exceptUserId)
    {
        var admins = await _userManager.GetUsersInRoleAsync("Admin");
        return admins.Any(user => user.Id != exceptUserId && (!user.LockoutEnd.HasValue || user.LockoutEnd <= DateTimeOffset.UtcNow));
    }

    private bool IsProtectedAdmin(ApplicationUser user) =>
        string.Equals(user.NormalizedEmail, _userManager.NormalizeEmail(ProtectedAdminEmail), StringComparison.OrdinalIgnoreCase);

    private async Task<UserDto> ToDtoAsync(ApplicationUser user)
    {
        var roles = await _userManager.GetRolesAsync(user);
        var active = !user.LockoutEnd.HasValue || user.LockoutEnd <= DateTimeOffset.UtcNow;
        return new UserDto(user.Id, user.DisplayName ?? string.Empty, user.Email ?? string.Empty, roles.ToArray(), active);
    }

    private ObjectResult IdentityError(IEnumerable<IdentityError> errors) =>
        BadRequest(new ApiResponse<object>(false, null, string.Join(" ", errors.Select(error => error.Description))));
}