using System.Globalization;
using LibraryManagementSystem.Data;
using LibraryManagementSystem.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace LibraryManagementSystem.Services;

public sealed class SystemSettingsService : ISystemSettingsService
{
    private readonly ApplicationDbContext _dbContext;
    private readonly LibrarySettings _defaults;

    public SystemSettingsService(ApplicationDbContext dbContext, IOptions<LibrarySettings> defaults)
    {
        _dbContext = dbContext;
        _defaults = defaults.Value;
    }

    public async Task<LibrarySettings> GetLibrarySettingsAsync(CancellationToken cancellationToken = default)
    {
        var stored = await _dbContext.SystemSettings.AsNoTracking().ToDictionaryAsync(setting => setting.Key, setting => setting.Value, cancellationToken);
        var defaults = ToValues(_defaults);
        var missing = defaults.Where(pair => !stored.ContainsKey(pair.Key)).ToArray();
        if (missing.Length > 0)
        {
            _dbContext.SystemSettings.AddRange(missing.Select(pair => new SystemSetting
            {
                Key = pair.Key,
                Value = pair.Value.Value,
                Description = pair.Value.Description
            }));
            await _dbContext.SaveChangesAsync(cancellationToken);
            foreach (var pair in missing)
            {
                stored[pair.Key] = pair.Value.Value;
            }
        }

        return FromValues(stored);
    }

    public async Task SaveLibrarySettingsAsync(LibrarySettings settings, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(settings.LibraryName) || settings.BorrowingDurationDays is < 1 or > 365 ||
            settings.MaximumBooksPerMember is < 1 or > 50 || settings.FineRatePerDay is < 0 or > 10000 ||
            settings.MaximumRenewalCount is < 0 or > 20 || settings.ReminderDaysBeforeDue is < 0 or > 30)
        {
            throw new ArgumentOutOfRangeException(nameof(settings), "Library settings are outside supported limits.");
        }

        var values = ToValues(settings);

        var keys = values.Keys.ToArray();
        var existing = await _dbContext.SystemSettings.Where(setting => keys.Contains(setting.Key)).ToListAsync(cancellationToken);
        foreach (var pair in values)
        {
            var setting = existing.SingleOrDefault(item => item.Key == pair.Key);
            if (setting is null)
            {
                _dbContext.SystemSettings.Add(new SystemSetting
                {
                    Key = pair.Key,
                    Value = pair.Value.Value,
                    Description = pair.Value.Description
                });
            }
            else
            {
                setting.Value = pair.Value.Value;
                setting.Description = pair.Value.Description;
            }
        }

        await _dbContext.SaveChangesAsync(cancellationToken);
    }

    public Task ResetLibrarySettingsAsync(CancellationToken cancellationToken = default) =>
        SaveLibrarySettingsAsync(_defaults, cancellationToken);

    private static Dictionary<string, (string Value, string Description)> ToValues(LibrarySettings settings) => new()
    {
        ["LibraryName"] = (settings.LibraryName.Trim(), "Library display name"),
        ["LibraryLogoPath"] = (settings.LibraryLogoPath?.Trim() ?? string.Empty, "Library logo path"),
        ["LibraryAddress"] = (settings.LibraryAddress?.Trim() ?? string.Empty, "Library address"),
        ["LibraryPhoneNumber"] = (settings.LibraryPhoneNumber?.Trim() ?? string.Empty, "Library phone number"),
        ["LibraryEmail"] = (settings.LibraryEmail?.Trim() ?? string.Empty, "Library contact email"),
        ["LibraryWebsite"] = (settings.LibraryWebsite?.Trim() ?? string.Empty, "Library website"),
        ["LibraryOpeningHours"] = (settings.LibraryOpeningHours?.Trim() ?? string.Empty, "Library opening hours"),
        ["BorrowingDurationDays"] = (settings.BorrowingDurationDays.ToString(CultureInfo.InvariantCulture), "Standard checkout duration in days"),
        ["MaximumBooksPerMember"] = (settings.MaximumBooksPerMember.ToString(CultureInfo.InvariantCulture), "Maximum active copies per member"),
        ["FineRatePerDay"] = (settings.FineRatePerDay.ToString(CultureInfo.InvariantCulture), "Overdue fine assessed per day"),
        ["MaximumRenewalCount"] = (settings.MaximumRenewalCount.ToString(CultureInfo.InvariantCulture), "Maximum number of renewals allowed"),
        ["BookRenewalEnabled"] = (settings.BookRenewalEnabled.ToString(CultureInfo.InvariantCulture), "Whether book renewals are allowed"),
        ["BookReservationEnabled"] = (settings.BookReservationEnabled.ToString(CultureInfo.InvariantCulture), "Whether book reservations are allowed"),
        ["OverdueNotificationsEnabled"] = (settings.OverdueNotificationsEnabled.ToString(CultureInfo.InvariantCulture), "Whether overdue notifications are enabled"),
        ["BorrowingRemindersEnabled"] = (settings.BorrowingRemindersEnabled.ToString(CultureInfo.InvariantCulture), "Whether borrowing reminders are enabled"),
        ["ReminderDaysBeforeDue"] = (settings.ReminderDaysBeforeDue.ToString(CultureInfo.InvariantCulture), "Days before due date to send reminders"),
        ["DefaultLanguage"] = (settings.DefaultLanguage?.Trim() ?? string.Empty, "Default application language"),
        ["Currency"] = (settings.Currency?.Trim() ?? string.Empty, "Library currency code"),
        ["DateFormat"] = (settings.DateFormat?.Trim() ?? string.Empty, "Preferred date format"),
        ["TimeZone"] = (settings.TimeZone?.Trim() ?? string.Empty, "Library time zone")
    };

    private LibrarySettings FromValues(IReadOnlyDictionary<string, string> stored) => new()
    {
        LibraryName = ReadString(stored, "LibraryName", _defaults.LibraryName),
        LibraryLogoPath = ReadString(stored, "LibraryLogoPath", _defaults.LibraryLogoPath ?? string.Empty),
        LibraryAddress = ReadString(stored, "LibraryAddress", _defaults.LibraryAddress),
        LibraryPhoneNumber = ReadString(stored, "LibraryPhoneNumber", _defaults.LibraryPhoneNumber),
        LibraryEmail = ReadString(stored, "LibraryEmail", _defaults.LibraryEmail),
        LibraryWebsite = ReadString(stored, "LibraryWebsite", _defaults.LibraryWebsite),
        LibraryOpeningHours = ReadString(stored, "LibraryOpeningHours", _defaults.LibraryOpeningHours),
        BorrowingDurationDays = ReadInt(stored, "BorrowingDurationDays", _defaults.BorrowingDurationDays),
        MaximumBooksPerMember = ReadInt(stored, "MaximumBooksPerMember", _defaults.MaximumBooksPerMember),
        FineRatePerDay = ReadDecimal(stored, "FineRatePerDay", _defaults.FineRatePerDay),
        MaximumRenewalCount = ReadInt(stored, "MaximumRenewalCount", _defaults.MaximumRenewalCount),
        BookRenewalEnabled = ReadBool(stored, "BookRenewalEnabled", _defaults.BookRenewalEnabled),
        BookReservationEnabled = ReadBool(stored, "BookReservationEnabled", _defaults.BookReservationEnabled),
        OverdueNotificationsEnabled = ReadBool(stored, "OverdueNotificationsEnabled", _defaults.OverdueNotificationsEnabled),
        BorrowingRemindersEnabled = ReadBool(stored, "BorrowingRemindersEnabled", _defaults.BorrowingRemindersEnabled),
        ReminderDaysBeforeDue = ReadInt(stored, "ReminderDaysBeforeDue", _defaults.ReminderDaysBeforeDue),
        DefaultLanguage = ReadString(stored, "DefaultLanguage", _defaults.DefaultLanguage),
        Currency = ReadString(stored, "Currency", _defaults.Currency),
        DateFormat = ReadString(stored, "DateFormat", _defaults.DateFormat),
        TimeZone = ReadString(stored, "TimeZone", _defaults.TimeZone)
    };

    private static string ReadString(IReadOnlyDictionary<string, string> stored, string key, string fallback) =>
        stored.TryGetValue(key, out var value) ? value : fallback;

    private static int ReadInt(IReadOnlyDictionary<string, string> stored, string key, int fallback) =>
        stored.TryGetValue(key, out var value) && int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed) ? parsed : fallback;

    private static decimal ReadDecimal(IReadOnlyDictionary<string, string> stored, string key, decimal fallback) =>
        stored.TryGetValue(key, out var value) && decimal.TryParse(value, NumberStyles.Number, CultureInfo.InvariantCulture, out var parsed) ? parsed : fallback;

    private static bool ReadBool(IReadOnlyDictionary<string, string> stored, string key, bool fallback) =>
        stored.TryGetValue(key, out var value) && bool.TryParse(value, out var parsed) ? parsed : fallback;
}