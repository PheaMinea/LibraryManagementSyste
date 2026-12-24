using LibraryManagementSystem.Models;
using LibraryManagementSystem.Services;
using LibraryManagementSystem.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace LibraryManagementSystem.Controllers;

[Authorize(Roles = "Admin")]
public class SystemSettingsController : Controller
{
    private readonly ISystemSettingsService _settingsService;
    private readonly ITelegramNotificationService _telegramNotificationService;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly IWebHostEnvironment _environment;

    public SystemSettingsController(
        ISystemSettingsService settingsService,
        ITelegramNotificationService telegramNotificationService,
        UserManager<ApplicationUser> userManager,
        IWebHostEnvironment environment)
    {
        _settingsService = settingsService;
        _telegramNotificationService = telegramNotificationService;
        _userManager = userManager;
        _environment = environment;
    }

    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        var settings = await _settingsService.GetLibrarySettingsAsync(cancellationToken);
        return View(await ToViewModelAsync(settings));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [RequestSizeLimit(2_200_000)]
    public async Task<IActionResult> Index(LibrarySettingsFormViewModel model, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            model.TelegramSettings = await _telegramNotificationService.GetSettingsStatusAsync(cancellationToken);
            await PopulateAdminProfileAsync(model);
            return View(model);
        }

        var existing = await _settingsService.GetLibrarySettingsAsync(cancellationToken);
        var logoPath = model.RemoveLibraryLogo ? null : existing.LibraryLogoPath;
        string? newLogoPath = null;
        try
        {
            if (model.LogoFile is { Length: > 0 })
            {
                newLogoPath = await SaveLogoAsync(model.LogoFile, cancellationToken);
                logoPath = newLogoPath;
            }
        }
        catch (InvalidDataException exception)
        {
            ModelState.AddModelError(nameof(model.LogoFile), exception.Message);
            model.LibraryLogoPath = existing.LibraryLogoPath;
            model.TelegramSettings = await _telegramNotificationService.GetSettingsStatusAsync(cancellationToken);
            await PopulateAdminProfileAsync(model);
            return View(model);
        }

        var settings = new LibrarySettings
        {
            LibraryName = model.LibraryName.Trim(),
            LibraryLogoPath = logoPath,
            LibraryAddress = model.LibraryAddress?.Trim() ?? string.Empty,
            LibraryPhoneNumber = model.LibraryPhoneNumber?.Trim() ?? string.Empty,
            LibraryEmail = model.LibraryEmail?.Trim() ?? string.Empty,
            LibraryWebsite = model.LibraryWebsite?.Trim() ?? string.Empty,
            LibraryOpeningHours = model.LibraryOpeningHours?.Trim() ?? string.Empty,
            BorrowingDurationDays = model.BorrowingDurationDays,
            MaximumBooksPerMember = model.MaximumBooksPerMember,
            FineRatePerDay = model.FineRatePerDay,
            MaximumRenewalCount = model.MaximumRenewalCount,
            BookRenewalEnabled = model.BookRenewalEnabled,
            BookReservationEnabled = model.BookReservationEnabled,
            OverdueNotificationsEnabled = model.OverdueNotificationsEnabled,
            BorrowingRemindersEnabled = model.BorrowingRemindersEnabled,
            ReminderDaysBeforeDue = model.ReminderDaysBeforeDue,
            DefaultLanguage = model.DefaultLanguage,
            Currency = model.Currency,
            DateFormat = model.DateFormat,
            TimeZone = model.TimeZone
        };

        try
        {
            await _settingsService.SaveLibrarySettingsAsync(settings, cancellationToken);
        }
        catch (Exception exception) when (exception is DbUpdateException or ArgumentOutOfRangeException)
        {
            if (newLogoPath is not null)
            {
                DeleteManagedLogo(newLogoPath);
            }

            ModelState.AddModelError(string.Empty, "Settings could not be saved. Please try again.");
            model.LibraryLogoPath = existing.LibraryLogoPath;
            model.TelegramSettings = await _telegramNotificationService.GetSettingsStatusAsync(cancellationToken);
            await PopulateAdminProfileAsync(model);
            return View(model);
        }

        if (!string.Equals(existing.LibraryLogoPath, logoPath, StringComparison.Ordinal))
        {
            DeleteManagedLogo(existing.LibraryLogoPath);
        }

        TempData["Success"] = "LIBRARY_SETTINGS_SAVED";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveTelegram(TelegramSettingsViewModel model, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid || model.Enabled && string.IsNullOrWhiteSpace(model.ChatId))
        {
            TempData["Error"] = "TELEGRAM_SETTINGS_INVALID";
            return RedirectToAction(nameof(Index));
        }

        try
        {
            await _telegramNotificationService.SaveSettingsAsync(model.Enabled, model.BotToken, model.ChatId, cancellationToken);
            TempData["Success"] = "TELEGRAM_SETTINGS_SAVED";
        }
        catch (Exception exception) when (exception is ArgumentException or DbUpdateException)
        {
            TempData["Error"] = "TELEGRAM_SETTINGS_INVALID";
        }

        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> TestTelegramConnection(CancellationToken cancellationToken)
    {
        var result = await _telegramNotificationService.TestConnectionAsync(cancellationToken);
        SetTelegramActionMessage(result, "TELEGRAM_CONNECTION_OK", "TELEGRAM_CONNECTION_FAILED", "TELEGRAM_CONNECTION_SETTINGS_ERROR");
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SendTelegramTestMessage(CancellationToken cancellationToken)
    {
        var result = await _telegramNotificationService.SendTestMessageAsync(cancellationToken);
        SetTelegramActionMessage(result, "TELEGRAM_TEST_MESSAGE_SENT", "TELEGRAM_TEST_MESSAGE_FAILED", "TELEGRAM_TEST_MESSAGE_SETTINGS_ERROR");
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SendTelegramDailySummary(CancellationToken cancellationToken)
    {
        var result = await _telegramNotificationService.QueueDailySummaryAsync(cancellationToken);
        TempData[result.Success ? "Success" : "Error"] = result.Success
            ? "TELEGRAM_DAILY_SUMMARY_QUEUED"
            : result.AlreadyQueued
                ? "TELEGRAM_DAILY_SUMMARY_ALREADY_QUEUED"
                : "TELEGRAM_DAILY_SUMMARY_FAILED";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Reset(CancellationToken cancellationToken)
    {
        var current = await _settingsService.GetLibrarySettingsAsync(cancellationToken);
        await _settingsService.ResetLibrarySettingsAsync(cancellationToken);
        DeleteManagedLogo(current.LibraryLogoPath);
        TempData["Success"] = "Settings have been restored to their defaults.";
        return RedirectToAction(nameof(Index));
    }

    private async Task<LibrarySettingsFormViewModel> ToViewModelAsync(LibrarySettings settings)
    {
        var model = new LibrarySettingsFormViewModel
        {
            LibraryName = settings.LibraryName,
            LibraryLogoPath = settings.LibraryLogoPath,
            LibraryAddress = settings.LibraryAddress,
            LibraryPhoneNumber = settings.LibraryPhoneNumber,
            LibraryEmail = settings.LibraryEmail,
            LibraryWebsite = settings.LibraryWebsite,
            LibraryOpeningHours = settings.LibraryOpeningHours,
            BorrowingDurationDays = settings.BorrowingDurationDays,
            MaximumBooksPerMember = settings.MaximumBooksPerMember,
            FineRatePerDay = settings.FineRatePerDay,
            MaximumRenewalCount = settings.MaximumRenewalCount,
            BookRenewalEnabled = settings.BookRenewalEnabled,
            BookReservationEnabled = settings.BookReservationEnabled,
            OverdueNotificationsEnabled = settings.OverdueNotificationsEnabled,
            BorrowingRemindersEnabled = settings.BorrowingRemindersEnabled,
            ReminderDaysBeforeDue = settings.ReminderDaysBeforeDue,
            DefaultLanguage = settings.DefaultLanguage,
            Currency = settings.Currency,
            DateFormat = settings.DateFormat,
            TimeZone = settings.TimeZone
        };
        model.TelegramSettings = await _telegramNotificationService.GetSettingsStatusAsync();
        await PopulateAdminProfileAsync(model);
        return model;
    }

    private async Task PopulateAdminProfileAsync(LibrarySettingsFormViewModel model)
    {
        var user = await _userManager.GetUserAsync(User);
        model.AdminDisplayName = user?.DisplayName ?? User.Identity?.Name ?? string.Empty;
        model.AdminEmail = user?.Email ?? string.Empty;
        model.AdminRole = "Admin";
    }

    private void SetTelegramActionMessage(TelegramActionResult result, string successKey, string defaultFailureKey, string settingsFailureKey)
    {
        if (result.Success)
        {
            TempData["Success"] = successKey;
            return;
        }

        TempData["Error"] = result.FailureKind switch
        {
            TelegramFailureKind.Settings => settingsFailureKey,
            TelegramFailureKind.Network => "TELEGRAM_NETWORK_ERROR",
            TelegramFailureKind.ApiRejected => "TELEGRAM_API_ERROR",
            TelegramFailureKind.InvalidResponse => "TELEGRAM_RESPONSE_ERROR",
            _ => defaultFailureKey
        };

        if (result.FailureKind == TelegramFailureKind.ApiRejected && !string.IsNullOrWhiteSpace(result.ErrorDescription))
        {
            TempData["TelegramApiError"] = result.ErrorDescription;
        }
    }

    private async Task<string> SaveLogoAsync(IFormFile file, CancellationToken cancellationToken)
    {
        const long maximumLength = 2 * 1024 * 1024;
        if (file.Length > maximumLength)
        {
            throw new InvalidDataException("Choose an image smaller than 2 MB.");
        }

        var extension = Path.GetExtension(file.FileName).ToLowerInvariant();
        var expectedContentType = extension switch
        {
            ".png" => "image/png",
            ".jpg" or ".jpeg" => "image/jpeg",
            ".webp" => "image/webp",
            _ => null
        };
        if (expectedContentType is null || !string.Equals(file.ContentType, expectedContentType, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidDataException("Upload a PNG, JPEG, or WebP image.");
        }

        await using var input = file.OpenReadStream();
        var header = new byte[12];
        var read = await input.ReadAsync(header, cancellationToken);
        var validImage = extension switch
        {
            ".png" => read >= 8 && header.AsSpan(0, 8).SequenceEqual(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }),
            ".jpg" or ".jpeg" => read >= 3 && header[0] == 255 && header[1] == 216 && header[2] == 255,
            ".webp" => read >= 12 && header.AsSpan(0, 4).SequenceEqual("RIFF"u8) && header.AsSpan(8, 4).SequenceEqual("WEBP"u8),
            _ => false
        };
        if (!validImage)
        {
            throw new InvalidDataException("The uploaded file is not a valid supported image.");
        }

        input.Position = 0;
        var directory = GetLogoDirectory();
        Directory.CreateDirectory(directory);
        var fileName = $"{Guid.NewGuid():N}{extension}";
        var filePath = Path.Combine(directory, fileName);
        await using (var output = new FileStream(filePath, FileMode.CreateNew, FileAccess.Write, FileShare.None))
        {
            await input.CopyToAsync(output, cancellationToken);
        }

        return $"/uploads/system-settings/{fileName}";
    }

    private void DeleteManagedLogo(string? logoPath)
    {
        const string prefix = "/uploads/system-settings/";
        if (string.IsNullOrEmpty(logoPath) || !logoPath.StartsWith(prefix, StringComparison.Ordinal))
        {
            return;
        }

        var fileName = logoPath[prefix.Length..];
        if (Path.GetFileName(fileName) != fileName)
        {
            return;
        }

        var filePath = Path.Combine(GetLogoDirectory(), fileName);
        try
        {
            if (System.IO.File.Exists(filePath))
            {
                System.IO.File.Delete(filePath);
            }
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }

    private string GetLogoDirectory() => Path.Combine(_environment.WebRootPath ?? Path.Combine(_environment.ContentRootPath, "wwwroot"), "uploads", "system-settings");
}