using System.Globalization;
using LibraryManagementSystem.Data;
using LibraryManagementSystem.Models;
using LibraryManagementSystem.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace LibraryManagementSystem.Startup;

public static class IdentitySeeder
{
    private const string StaffEmail = "staff@library.com";
    private const string StaffDisplayName = "Library Staff";

    public static async Task SeedAsync(IServiceProvider services, ILogger logger)
    {
        await using var scope = services.CreateAsyncScope();
        var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<ApplicationRole>>();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var dbContext = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

        await dbContext.Database.CanConnectAsync();
        foreach (var roleName in new[] { "Admin", "Librarian", "Staff", "Member" })
        {
            if (!await roleManager.RoleExistsAsync(roleName))
            {
                var result = await roleManager.CreateAsync(new ApplicationRole { Name = roleName });
                if (!result.Succeeded)
                {
                    throw new InvalidOperationException($"Unable to create the {roleName} role: {string.Join("; ", result.Errors.Select(error => error.Description))}");
                }
            }
        }

        var configuration = scope.ServiceProvider.GetRequiredService<IConfiguration>();
        var defaults = configuration.GetSection("LibrarySettings").Get<LibrarySettings>() ?? new LibrarySettings();
        var initialSettings = new Dictionary<string, (string Value, string Description)>
        {
            ["LibraryName"] = (defaults.LibraryName, "Library display name"),
            ["LibraryAddress"] = (defaults.LibraryAddress, "Library address"),
            ["BorrowingDurationDays"] = (defaults.BorrowingDurationDays.ToString(CultureInfo.InvariantCulture), "Standard checkout duration in days"),
            ["MaximumBooksPerMember"] = (defaults.MaximumBooksPerMember.ToString(CultureInfo.InvariantCulture), "Maximum active copies per member"),
            ["FineRatePerDay"] = (defaults.FineRatePerDay.ToString(CultureInfo.InvariantCulture), "Overdue fine assessed per day")
        };
        var existingSettingKeys = await dbContext.SystemSettings.Select(setting => setting.Key).ToListAsync();
        foreach (var setting in initialSettings.Where(setting => !existingSettingKeys.Contains(setting.Key)))
        {
            dbContext.SystemSettings.Add(new SystemSetting
            {
                Key = setting.Key,
                Value = setting.Value.Value,
                Description = setting.Value.Description
            });
        }

        await dbContext.SaveChangesAsync();
        var adminEmail = configuration["BootstrapAdmin:Email"];
        var adminPassword = configuration["BootstrapAdmin:Password"];
        if (string.IsNullOrWhiteSpace(adminEmail) || string.IsNullOrWhiteSpace(adminPassword))
        {
            logger.LogWarning("No bootstrap administrator was created. Set BootstrapAdmin__Email and BootstrapAdmin__Password through user secrets or environment variables.");
            return;
        }

        var admin = await userManager.FindByEmailAsync(adminEmail);
        if (admin is null)
        {
            admin = new ApplicationUser
            {
                UserName = adminEmail,
                Email = adminEmail,
                EmailConfirmed = true,
                DisplayName = "Library Administrator"
            };
            var allowPasswordPolicyBypass = configuration.GetValue<bool>("BootstrapAdmin:AllowPasswordPolicyBypass");
            var createResult = allowPasswordPolicyBypass
                ? await CreateWithIdentityPasswordHashAsync(userManager, admin, adminPassword)
                : await userManager.CreateAsync(admin, adminPassword);
            if (!createResult.Succeeded)
            {
                throw new InvalidOperationException($"Unable to create the bootstrap administrator: {string.Join("; ", createResult.Errors.Select(error => error.Description))}");
            }
        }

        if (!await userManager.IsInRoleAsync(admin, "Admin"))
        {
            var roleResult = await userManager.AddToRoleAsync(admin, "Admin");
            if (!roleResult.Succeeded)
            {
                throw new InvalidOperationException($"Unable to assign the Admin role: {string.Join("; ", roleResult.Errors.Select(error => error.Description))}");
            }
        }
    }

    public static async Task SeedStaffAccountAsync(IServiceProvider services, IConfiguration configuration, ILogger logger)
    {
        await using var scope = services.CreateAsyncScope();
        var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<ApplicationRole>>();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var dbContext = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

        if (!await dbContext.Database.CanConnectAsync())
        {
            throw new InvalidOperationException("Unable to connect to the configured library database.");
        }

        var password = configuration["BootstrapStaff:Password"];
        if (string.IsNullOrWhiteSpace(password))
        {
            throw new InvalidOperationException("Set BootstrapStaff:Password in local User Secrets before seeding the Staff account.");
        }

        if (!await roleManager.RoleExistsAsync("Staff"))
        {
            var roleResult = await roleManager.CreateAsync(new ApplicationRole { Name = "Staff" });
            if (!roleResult.Succeeded)
            {
                throw new InvalidOperationException($"Unable to create the Staff role: {string.Join("; ", roleResult.Errors.Select(error => error.Description))}");
            }
        }

        var user = await userManager.FindByEmailAsync(StaffEmail);
        var created = user is null;
        if (user is null)
        {
            user = new ApplicationUser
            {
                UserName = StaffEmail,
                Email = StaffEmail,
                EmailConfirmed = true,
                DisplayName = StaffDisplayName,
                LockoutEnabled = true
            };

            var createResult = await userManager.CreateAsync(user, password);
            if (!createResult.Succeeded)
            {
                throw new InvalidOperationException($"Unable to create the Staff account: {string.Join("; ", createResult.Errors.Select(error => error.Description))}");
            }
        }
        else if (!await userManager.CheckPasswordAsync(user, password))
        {
            throw new InvalidOperationException("A Staff account with this email already exists, but its password does not match the configured bootstrap password. No password was changed.");
        }

        var currentRoles = await userManager.GetRolesAsync(user);
        if (currentRoles.Any(role => !string.Equals(role, "Staff", StringComparison.OrdinalIgnoreCase)))
        {
            throw new InvalidOperationException("The existing account has another role assigned; no role changes were made.");
        }

        if (!currentRoles.Contains("Staff", StringComparer.OrdinalIgnoreCase))
        {
            var addRoleResult = await userManager.AddToRoleAsync(user, "Staff");
            if (!addRoleResult.Succeeded)
            {
                throw new InvalidOperationException($"Unable to assign the Staff role: {string.Join("; ", addRoleResult.Errors.Select(error => error.Description))}");
            }
        }

        var userUpdated = false;
        if (user.DisplayName != StaffDisplayName)
        {
            user.DisplayName = StaffDisplayName;
            userUpdated = true;
        }

        if (!user.EmailConfirmed)
        {
            user.EmailConfirmed = true;
            userUpdated = true;
        }

        if (!user.LockoutEnabled)
        {
            user.LockoutEnabled = true;
            userUpdated = true;
        }

        if (userUpdated)
        {
            var updateResult = await userManager.UpdateAsync(user);
            if (!updateResult.Succeeded)
            {
                throw new InvalidOperationException($"Unable to update the Staff account: {string.Join("; ", updateResult.Errors.Select(error => error.Description))}");
            }
        }

        if (user.LockoutEnd.HasValue)
        {
            var unlockResult = await userManager.SetLockoutEndDateAsync(user, null);
            if (!unlockResult.Succeeded)
            {
                throw new InvalidOperationException($"Unable to activate the Staff account: {string.Join("; ", unlockResult.Errors.Select(error => error.Description))}");
            }
        }

        if (!await userManager.CheckPasswordAsync(user, password) ||
            !await userManager.IsInRoleAsync(user, "Staff") ||
            user.LockoutEnd.HasValue)
        {
            throw new InvalidOperationException("Staff account verification failed after seeding.");
        }

        logger.LogInformation("Staff account provisioning and Identity verification succeeded. Created: {Created}; role: Staff; active: true.", created);
    }

    private static async Task<IdentityResult> CreateWithIdentityPasswordHashAsync(
        UserManager<ApplicationUser> userManager,
        ApplicationUser user,
        string password)
    {
        user.PasswordHash = userManager.PasswordHasher.HashPassword(user, password);
        return await userManager.CreateAsync(user);
    }
}