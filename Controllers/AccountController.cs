using LibraryManagementSystem.Models;
using LibraryManagementSystem.Data;
using LibraryManagementSystem.Services;
using LibraryManagementSystem.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace LibraryManagementSystem.Controllers;

public class AccountController : Controller
{
    private readonly SignInManager<ApplicationUser> _signInManager;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly RoleManager<ApplicationRole> _roleManager;
    private readonly ApplicationDbContext _dbContext;
    private readonly ITelegramNotificationService _telegramNotificationService;

    public AccountController(
        SignInManager<ApplicationUser> signInManager,
        UserManager<ApplicationUser> userManager,
        RoleManager<ApplicationRole> roleManager,
        ApplicationDbContext dbContext,
        ITelegramNotificationService telegramNotificationService)
    {
        _signInManager = signInManager;
        _userManager = userManager;
        _roleManager = roleManager;
        _dbContext = dbContext;
        _telegramNotificationService = telegramNotificationService;
    }

    [AllowAnonymous]
    [HttpGet]
    public IActionResult Login(string? returnUrl = null)
    {
        if (User.Identity?.IsAuthenticated == true)
        {
            return RedirectAuthenticatedUser();
        }

        return View(new LoginViewModel { ReturnUrl = Url.IsLocalUrl(returnUrl) ? returnUrl : null });
    }

    [AllowAnonymous]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Login(LoginViewModel model)
    {
        model.ReturnUrl = Url.IsLocalUrl(model.ReturnUrl) ? model.ReturnUrl : null;
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var user = await _userManager.FindByEmailAsync(model.Email.Trim());
        if (user is null || !await HasStaffRoleAsync(user))
        {
            ModelState.AddModelError(string.Empty, "Invalid email or password.");
            return View(model);
        }

        var result = await _signInManager.PasswordSignInAsync(user, model.Password, model.RememberMe, lockoutOnFailure: true);
        if (result.Succeeded)
        {
            return model.ReturnUrl is not null ? LocalRedirect(model.ReturnUrl) : RedirectToAction("Index", "Dashboard");
        }

        ModelState.AddModelError(string.Empty, result.IsLockedOut
            ? "This account is temporarily locked. Try again later."
            : "Invalid email or password.");
        return View(model);
    }

    [AllowAnonymous]
    [HttpGet]
    public IActionResult MemberLogin()
    {
        if (User.Identity?.IsAuthenticated == true)
        {
            return RedirectAuthenticatedUser();
        }

        return View("MemberLogin", new LoginViewModel());
    }

    [AllowAnonymous]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> MemberLogin(LoginViewModel model)
    {
        if (!ModelState.IsValid)
        {
            return View("MemberLogin", model);
        }

        var user = await _userManager.FindByEmailAsync(model.Email.Trim());
        if (user is null || !await _userManager.IsInRoleAsync(user, "Member"))
        {
            ModelState.AddModelError(string.Empty, "Invalid email or password.");
            return View("MemberLogin", model);
        }

        var result = await _signInManager.PasswordSignInAsync(user, model.Password, model.RememberMe, lockoutOnFailure: true);
        if (result.Succeeded)
        {
            return RedirectToAction("Index", "MemberPortal");
        }

        ModelState.AddModelError(string.Empty, result.IsLockedOut
            ? "This account is temporarily locked. Try again later."
            : "Invalid email or password.");
        return View("MemberLogin", model);
    }

    [AllowAnonymous]
    [HttpGet]
    public IActionResult Register()
    {
        if (User.Identity?.IsAuthenticated == true)
        {
            return RedirectAuthenticatedUser();
        }

        return View(new MemberRegistrationViewModel());
    }

    [AllowAnonymous]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Register(MemberRegistrationViewModel model, CancellationToken cancellationToken)
    {
        model.Email = model.Email?.Trim() ?? string.Empty;
        model.FullName = model.FullName?.Trim() ?? string.Empty;
        if (ModelState.IsValid && await _userManager.FindByEmailAsync(model.Email) is not null)
        {
            ModelState.AddModelError(nameof(model.Email), "An account with this email already exists.");
        }

        var matchingMembers = ModelState.IsValid
            ? await _dbContext.Members
                .Where(member => member.Email.ToUpper() == model.Email.ToUpper())
                .Take(2)
                .ToListAsync(cancellationToken)
            : [];
        if (matchingMembers.Count > 1)
        {
            ModelState.AddModelError(nameof(model.Email), "This email is associated with multiple library profiles. Please contact the library desk.");
        }
        else if (matchingMembers.SingleOrDefault() is { } existingMember)
        {
            if (!existingMember.IsActive)
            {
                ModelState.AddModelError(nameof(model.Email), "This library membership is inactive. Please contact the library desk.");
            }
            else if (!string.IsNullOrEmpty(existingMember.ApplicationUserId))
            {
                ModelState.AddModelError(nameof(model.Email), "This library profile is already connected to an account.");
            }
        }

        if (!ModelState.IsValid)
        {
            return View(model);
        }

        if (!await _roleManager.RoleExistsAsync("Member"))
        {
            var roleResult = await _roleManager.CreateAsync(new ApplicationRole { Name = "Member" });
            if (!roleResult.Succeeded)
            {
                ModelState.AddModelError(string.Empty, "Member registration is temporarily unavailable.");
                return View(model);
            }
        }

        await using var transaction = await _dbContext.Database.BeginTransactionAsync(cancellationToken);
        var user = new ApplicationUser
        {
            UserName = model.Email,
            Email = model.Email,
            DisplayName = model.FullName
        };
        var createResult = await _userManager.CreateAsync(user, model.Password);
        if (!createResult.Succeeded)
        {
            foreach (var error in createResult.Errors)
            {
                ModelState.AddModelError(error.Code is "DuplicateEmail" or "InvalidEmail" ? nameof(model.Email) : nameof(model.Password), error.Description);
            }

            return View(model);
        }

        var addRoleResult = await _userManager.AddToRoleAsync(user, "Member");
        if (!addRoleResult.Succeeded)
        {
            ModelState.AddModelError(string.Empty, "Member registration is temporarily unavailable.");
            return View(model);
        }

        var member = matchingMembers.SingleOrDefault() ?? new Member
        {
            MemberNumber = $"M-{Guid.NewGuid():N}"[..30],
            FullName = model.FullName,
            Email = model.Email,
            JoinedAtUtc = DateTime.UtcNow,
            IsActive = true
        };
        member.ApplicationUserId = user.Id;
        if (member.Id == 0)
        {
            _dbContext.Members.Add(member);
        }

        await _dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        await _telegramNotificationService.QueueMemberRegisteredAsync(member.Id, DateTime.UtcNow, CancellationToken.None);
        await _signInManager.SignInAsync(user, isPersistent: false);
        return RedirectToAction("Index", "MemberPortal");
    }

    [Authorize(Roles = "Admin")]
    [HttpGet]
    public IActionResult ChangePassword() => View(new ChangePasswordViewModel());

    [Authorize(Roles = "Admin")]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ChangePassword(ChangePasswordViewModel model)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var user = await _userManager.GetUserAsync(User);
        if (user is null)
        {
            return Challenge();
        }

        var result = await _userManager.ChangePasswordAsync(user, model.CurrentPassword, model.NewPassword);
        if (!result.Succeeded)
        {
            foreach (var error in result.Errors)
            {
                ModelState.AddModelError(string.Empty, error.Description);
            }

            return View(model);
        }

        await _signInManager.RefreshSignInAsync(user);
        TempData["Success"] = "Your password has been changed.";
        return User.IsInRole("Admin")
            ? RedirectToAction("Index", "SystemSettings")
            : User.IsInRole("Member")
                ? RedirectToAction("Index", "MemberPortal")
                : RedirectToAction("Index", "Dashboard");
    }

    [Authorize]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        var wasMember = User.IsInRole("Member");
        await _signInManager.SignOutAsync();
        return wasMember ? RedirectToAction("Index", "Home") : RedirectToAction(nameof(Login));
    }

    [AllowAnonymous]
    [HttpGet]
    public IActionResult AccessDenied() => View();

    private IActionResult RedirectAuthenticatedUser()
    {
        if (User.IsInRole("Member"))
        {
            return RedirectToAction("Index", "MemberPortal");
        }

        return User.IsInRole("Admin") || User.IsInRole("Librarian") || User.IsInRole("Staff")
            ? RedirectToAction("Index", "Dashboard")
            : RedirectToAction(nameof(AccessDenied));
    }

    private async Task<bool> HasStaffRoleAsync(ApplicationUser user) =>
        await _userManager.IsInRoleAsync(user, "Admin") ||
        await _userManager.IsInRoleAsync(user, "Librarian") ||
        await _userManager.IsInRoleAsync(user, "Staff");
}