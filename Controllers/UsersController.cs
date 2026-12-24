using LibraryManagementSystem.Models;
using LibraryManagementSystem.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace LibraryManagementSystem.Controllers;

[Authorize(Roles = "Admin")]
public class UsersController : Controller
{
    private static readonly string[] LibraryRoles = ["Admin", "Librarian", "Staff"];
    private const string ProtectedAdminEmail = "admin@library.com";
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly RoleManager<ApplicationRole> _roleManager;

    public UsersController(UserManager<ApplicationUser> userManager, RoleManager<ApplicationRole> roleManager)
    {
        _userManager = userManager;
        _roleManager = roleManager;
    }

    public async Task<IActionResult> Index(string? search, int page = 1, CancellationToken cancellationToken = default)
    {
        const int pageSize = 20;
        page = Math.Max(1, page);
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
        var viewModels = new List<UserListItemViewModel>(rows.Count);
        foreach (var user in rows)
        {
            var roles = await _userManager.GetRolesAsync(user);
            viewModels.Add(new UserListItemViewModel
            {
                Id = user.Id,
                DisplayName = user.DisplayName ?? string.Empty,
                Email = user.Email ?? string.Empty,
                RoleName = string.Join(", ", roles),
                IsActive = !user.LockoutEnd.HasValue || user.LockoutEnd <= DateTimeOffset.UtcNow
            });
        }

        return View(new PageViewModel<UserListItemViewModel>
        {
            Items = viewModels,
            Page = page,
            PageSize = pageSize,
            TotalItems = total,
            Search = search
        });
    }

    [HttpGet]
    public async Task<IActionResult> Create(CancellationToken cancellationToken)
    {
        var model = new UserCreateViewModel();
        await PopulateRolesAsync(model, cancellationToken);
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(UserCreateViewModel model, CancellationToken cancellationToken)
    {
        await PopulateRolesAsync(model, cancellationToken);
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        if (!await _roleManager.RoleExistsAsync(model.RoleName))
        {
            ModelState.AddModelError(nameof(model.RoleName), "Select an available role.");
            return View(model);
        }

        var user = new ApplicationUser
        {
            UserName = model.Email.Trim(),
            Email = model.Email.Trim(),
            EmailConfirmed = true,
            DisplayName = model.DisplayName.Trim(),
            LockoutEnabled = true
        };
        var result = await _userManager.CreateAsync(user, model.Password);
        if (!result.Succeeded)
        {
            AddIdentityErrors(result.Errors);
            return View(model);
        }

        var roleResult = await _userManager.AddToRoleAsync(user, model.RoleName);
        if (!roleResult.Succeeded)
        {
            await _userManager.DeleteAsync(user);
            AddIdentityErrors(roleResult.Errors);
            return View(model);
        }

        TempData["Success"] = "Staff account created. The password was securely hashed by ASP.NET Core Identity.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Edit(string id, CancellationToken cancellationToken)
    {
        var user = await _userManager.FindByIdAsync(id);
        if (user is null)
        {
            return NotFound();
        }

        if (IsProtectedAdmin(user))
        {
            return NotFound();
        }

        var roles = await _userManager.GetRolesAsync(user);
        var model = new UserEditViewModel
        {
            Id = user.Id,
            DisplayName = user.DisplayName ?? string.Empty,
            Email = user.Email ?? string.Empty,
            RoleName = roles.FirstOrDefault() ?? "Staff",
            IsActive = !user.LockoutEnd.HasValue || user.LockoutEnd <= DateTimeOffset.UtcNow
        };
        await PopulateRolesAsync(model, cancellationToken);
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(string id, UserEditViewModel model, CancellationToken cancellationToken)
    {
        if (id != model.Id)
        {
            return BadRequest();
        }

        await PopulateRolesAsync(model, cancellationToken);
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var user = await _userManager.FindByIdAsync(id);
        if (user is null)
        {
            return NotFound();
        }

        if (IsProtectedAdmin(user))
        {
            return NotFound();
        }

        if (!await _roleManager.RoleExistsAsync(model.RoleName))
        {
            ModelState.AddModelError(nameof(model.RoleName), "Select an available role.");
            return View(model);
        }

        var existingEmail = await _userManager.FindByEmailAsync(model.Email.Trim());
        if (existingEmail is not null && existingEmail.Id != user.Id)
        {
            ModelState.AddModelError(nameof(model.Email), "Another account already uses this email.");
            return View(model);
        }

        var currentRoles = await _userManager.GetRolesAsync(user);
        if (currentRoles.Contains("Admin") && model.RoleName != "Admin" && !await AnotherActiveAdminExistsAsync(user.Id))
        {
            ModelState.AddModelError(nameof(model.RoleName), "The last active administrator cannot be demoted.");
            return View(model);
        }

        user.DisplayName = model.DisplayName.Trim();
        user.Email = model.Email.Trim();
        user.UserName = model.Email.Trim();
        var updateResult = await _userManager.UpdateAsync(user);
        if (!updateResult.Succeeded)
        {
            AddIdentityErrors(updateResult.Errors);
            return View(model);
        }

        if (!currentRoles.SequenceEqual([model.RoleName], StringComparer.OrdinalIgnoreCase))
        {
            var removeResult = await _userManager.RemoveFromRolesAsync(user, currentRoles);
            var addResult = removeResult.Succeeded
                ? await _userManager.AddToRoleAsync(user, model.RoleName)
                : removeResult;
            if (!addResult.Succeeded)
            {
                AddIdentityErrors(addResult.Errors);
                return View(model);
            }
        }

        TempData["Success"] = "Staff account updated.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SetStatus(string id, bool isActive)
    {
        var user = await _userManager.FindByIdAsync(id);
        if (user is null)
        {
            return NotFound();
        }

        if (IsProtectedAdmin(user))
        {
            return NotFound();
        }

        if (!isActive && user.Id == _userManager.GetUserId(User))
        {
            TempData["Error"] = "You cannot deactivate your own signed-in account.";
            return RedirectToAction(nameof(Index));
        }

        if (!isActive && await _userManager.IsInRoleAsync(user, "Admin") && !await AnotherActiveAdminExistsAsync(id))
        {
            TempData["Error"] = "The last active administrator cannot be deactivated.";
            return RedirectToAction(nameof(Index));
        }

        user.LockoutEnabled = true;
        user.LockoutEnd = isActive ? null : DateTimeOffset.UtcNow.AddYears(100);
        var result = await _userManager.UpdateAsync(user);
        if (!result.Succeeded)
        {
            TempData["Error"] = string.Join(" ", result.Errors.Select(error => error.Description));
        }
        else
        {
            TempData["Success"] = isActive ? "Account activated." : "Account deactivated; its history is preserved.";
        }

        return RedirectToAction(nameof(Index));
    }

    private async Task PopulateRolesAsync(UserCreateViewModel model, CancellationToken cancellationToken)
    {
        var roles = await _roleManager.Roles.AsNoTracking().Where(role => LibraryRoles.Contains(role.Name!))
            .OrderBy(role => role.Name).ToListAsync(cancellationToken);
        model.Roles = roles.Select(role => new SelectListItem(role.Name, role.Name, role.Name == model.RoleName)).ToList();
    }

    private async Task PopulateRolesAsync(UserEditViewModel model, CancellationToken cancellationToken)
    {
        var roles = await _roleManager.Roles.AsNoTracking().Where(role => LibraryRoles.Contains(role.Name!))
            .OrderBy(role => role.Name).ToListAsync(cancellationToken);
        model.Roles = roles.Select(role => new SelectListItem(role.Name, role.Name, role.Name == model.RoleName)).ToList();
    }

    private async Task<bool> AnotherActiveAdminExistsAsync(string exceptUserId)
    {
        var admins = await _userManager.GetUsersInRoleAsync("Admin");
        return admins.Any(user => user.Id != exceptUserId && (!user.LockoutEnd.HasValue || user.LockoutEnd <= DateTimeOffset.UtcNow));
    }

    private bool IsProtectedAdmin(ApplicationUser user) =>
        string.Equals(user.NormalizedEmail, _userManager.NormalizeEmail(ProtectedAdminEmail), StringComparison.OrdinalIgnoreCase);

    private void AddIdentityErrors(IEnumerable<IdentityError> errors)
    {
        foreach (var error in errors)
        {
            ModelState.AddModelError(string.Empty, error.Description);
        }
    }
}