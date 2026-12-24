using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using LibraryManagementSystem.Data;
using LibraryManagementSystem.Models;
using LibraryManagementSystem.ViewModels;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;

namespace LibraryManagementSystem.Services;

public sealed class TelegramNotificationService : ITelegramNotificationService
{
    private const string EnabledKey = "Telegram.Enabled";
    private const string BotTokenKey = "Telegram.BotToken";
    private const string ChatIdKey = "Telegram.ChatId";
    private const string ClientName = "Telegram";

    private readonly ApplicationDbContext _dbContext;
    private readonly IDataProtector _tokenProtector;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IConfiguration _configuration;
    private readonly ISystemSettingsService _librarySettingsService;
    private readonly IStringLocalizer<SharedResource> _localizer;
    private readonly ILogger<TelegramNotificationService> _logger;

    public TelegramNotificationService(
        ApplicationDbContext dbContext,
        IDataProtectionProvider dataProtectionProvider,
        IHttpClientFactory httpClientFactory,
        IConfiguration configuration,
        ISystemSettingsService librarySettingsService,
        IStringLocalizer<SharedResource> localizer,
        ILogger<TelegramNotificationService> logger)
    {
        _dbContext = dbContext;
        _tokenProtector = dataProtectionProvider.CreateProtector("LibraryManagementSystem.Telegram.BotToken.v1");
        _httpClientFactory = httpClientFactory;
        _configuration = configuration;
        _librarySettingsService = librarySettingsService;
        _localizer = localizer;
        _logger = logger;
    }

    public async Task<TelegramSettingsViewModel> GetSettingsStatusAsync(CancellationToken cancellationToken = default)
    {
        var settings = await LoadSettingsAsync(cancellationToken);
        var hasToken = IsValidBotToken(settings.BotToken);
        var hasChatId = IsValidChatId(settings.ChatId);
        return new TelegramSettingsViewModel
        {
            Enabled = settings.Enabled,
            ChatId = settings.ChatId,
            HasBotToken = hasToken,
            TokenManagedExternally = settings.TokenManagedExternally,
            StatusKey = !settings.Enabled
                ? "TELEGRAM_STATUS_DISABLED"
                : hasToken && hasChatId
                    ? "TELEGRAM_STATUS_READY"
                    : "TELEGRAM_STATUS_INCOMPLETE"
        };
    }

    public async Task SaveSettingsAsync(bool enabled, string? botToken, string? chatId, CancellationToken cancellationToken = default)
    {
        var normalizedToken = botToken?.Trim();
        var normalizedChatId = chatId?.Trim() ?? string.Empty;
        var externalToken = _configuration["Telegram:BotToken"];

        if (!string.IsNullOrEmpty(normalizedToken) && !IsValidBotToken(normalizedToken))
        {
            throw new ArgumentException("Telegram settings are invalid.");
        }

        if (!string.IsNullOrEmpty(normalizedToken) && !string.IsNullOrWhiteSpace(externalToken))
        {
            throw new ArgumentException("The Telegram bot token is managed by server configuration.");
        }

        if (!string.IsNullOrEmpty(normalizedChatId) && !IsValidChatId(normalizedChatId) || enabled && string.IsNullOrEmpty(normalizedChatId))
        {
            throw new ArgumentException("Telegram settings are invalid.");
        }

        var existing = await _dbContext.SystemSettings
            .Where(setting => setting.Key == EnabledKey || setting.Key == BotTokenKey || setting.Key == ChatIdKey)
            .ToDictionaryAsync(setting => setting.Key, cancellationToken);
        var token = !string.IsNullOrWhiteSpace(externalToken)
            ? externalToken
            : !string.IsNullOrEmpty(normalizedToken)
                ? normalizedToken
                : UnprotectToken(existing.GetValueOrDefault(BotTokenKey)?.Value, out _);
        if (enabled && !IsValidBotToken(token))
        {
            throw new ArgumentException("Telegram settings are incomplete.");
        }

        SetSetting(existing, EnabledKey, enabled.ToString(CultureInfo.InvariantCulture), "Whether Telegram notifications are enabled");
        SetSetting(existing, ChatIdKey, normalizedChatId, "Telegram destination chat ID");
        if (!string.IsNullOrEmpty(normalizedToken))
        {
            SetSetting(existing, BotTokenKey, _tokenProtector.Protect(normalizedToken), "Protected Telegram bot token");
        }

        try
        {
            await _dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception)
        {
            _logger.LogError("Telegram settings could not be saved to SystemSettings ({ExceptionType}); no credential values were logged.", exception.GetType().Name);
            throw;
        }

        _logger.LogInformation(
            "Telegram settings saved to SystemSettings. Notifications enabled: {Enabled}; bot token updated: {BotTokenUpdated}; valid chat ID provided: {ChatIdValid}. Credential values were not logged.",
            enabled,
            !string.IsNullOrEmpty(normalizedToken),
            IsValidChatId(normalizedChatId));
    }

    public async Task<TelegramActionResult> TestConnectionAsync(CancellationToken cancellationToken = default)
    {
        var settings = await LoadSettingsAsync(cancellationToken);
        LogTestSettings(settings, includeChatId: false);
        if (!IsValidBotToken(settings.BotToken))
        {
            LogUnavailableBotToken(settings);
            return new TelegramActionResult(false, FailureKind: TelegramFailureKind.Settings);
        }

        var requestUri = $"https://api.telegram.org/bot{settings.BotToken}/getMe";
        var result = await SendApiRequestAsync(HttpMethod.Get, requestUri, null, "getMe", settings.BotToken, cancellationToken);
        return new TelegramActionResult(result.Success, FailureKind: result.FailureKind, ErrorDescription: result.ErrorDescription);
    }

    public async Task<TelegramActionResult> SendTestMessageAsync(CancellationToken cancellationToken = default)
    {
        var settings = await LoadSettingsAsync(cancellationToken);
        LogTestSettings(settings, includeChatId: true);
        if (!IsValidBotToken(settings.BotToken))
        {
            LogUnavailableBotToken(settings);
            return new TelegramActionResult(false, FailureKind: TelegramFailureKind.Settings);
        }

        if (!IsValidChatId(settings.ChatId))
        {
            _logger.LogWarning("Telegram test message was not sent because no valid chat ID is available. The chat ID was not logged.");
            return new TelegramActionResult(false, FailureKind: TelegramFailureKind.Settings);
        }

        var result = await SendMessageWithResultAsync(settings, _localizer["TELEGRAM_TEST_MESSAGE"].Value, cancellationToken);
        return new TelegramActionResult(result.Success, FailureKind: result.FailureKind, ErrorDescription: result.ErrorDescription);
    }

    public async Task<TelegramActionResult> QueueDailySummaryAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            var settings = await LoadSettingsAsync(cancellationToken);
            if (!IsDeliveryConfigured(settings))
            {
                return new TelegramActionResult(false);
            }

            var librarySettings = await _librarySettingsService.GetLibrarySettingsAsync(cancellationToken);
            var today = DateTime.UtcNow.Date;
            var tomorrow = today.AddDays(1);
            var now = DateTime.UtcNow;
            var borrowed = await _dbContext.BorrowingDetails.CountAsync(detail =>
                detail.Borrowing.BorrowedAtUtc >= today && detail.Borrowing.BorrowedAtUtc < tomorrow, cancellationToken);
            var returned = await _dbContext.BorrowingDetails.CountAsync(detail =>
                detail.ReturnedAtUtc >= today && detail.ReturnedAtUtc < tomorrow, cancellationToken);
            var overdue = await _dbContext.BorrowingDetails.CountAsync(detail =>
                detail.ReturnedAtUtc == null && detail.Borrowing.DueAtUtc < now, cancellationToken);
            var newMembers = await _dbContext.Members.CountAsync(member =>
                member.JoinedAtUtc >= today && member.JoinedAtUtc < tomorrow, cancellationToken);
            var fines = await _dbContext.Fines
                .Where(fine => fine.AssessedAtUtc >= today && fine.AssessedAtUtc < tomorrow)
                .SumAsync(fine => (decimal?)fine.Amount, cancellationToken) ?? 0m;
            var date = today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            var message = Localize("TELEGRAM_DAILY_SUMMARY_MESSAGE", date, borrowed, returned, overdue, newMembers,
                WebUtility.HtmlEncode($"{fines:F2} {librarySettings.Currency}"));
            var queued = await QueueMessageAsync($"daily-summary:{date}", message, cancellationToken);
            return new TelegramActionResult(queued, AlreadyQueued: !queued);
        }
        catch (Exception)
        {
            _logger.LogWarning("The Telegram daily summary could not be queued.");
            return new TelegramActionResult(false);
        }
    }

    public async Task QueueBorrowNotificationsAsync(int borrowingId, CancellationToken cancellationToken = default)
    {
        try
        {
            var settings = await LoadSettingsAsync(cancellationToken);
            if (!IsDeliveryConfigured(settings))
            {
                return;
            }

            var borrowing = await _dbContext.Borrowings.AsNoTracking()
                .Include(item => item.Member)
                .Include(item => item.Details).ThenInclude(detail => detail.BookCopy).ThenInclude(copy => copy.Book)
                .SingleOrDefaultAsync(item => item.Id == borrowingId, cancellationToken);
            if (borrowing is null)
            {
                return;
            }

            foreach (var detail in borrowing.Details)
            {
                var message = Localize("TELEGRAM_BORROWED_MESSAGE",
                    WebUtility.HtmlEncode(borrowing.Member.FullName),
                    WebUtility.HtmlEncode(detail.BookCopy.Book.Title),
                    FormatDate(borrowing.BorrowedAtUtc),
                    FormatDate(borrowing.DueAtUtc));
                await QueueMessageAsync($"borrow:{borrowing.Id}:{detail.Id}", message, cancellationToken);
            }
        }
        catch (Exception)
        {
            _logger.LogWarning("A Telegram borrowing notification could not be queued.");
        }
    }

    public async Task QueueReturnNotificationsAsync(IReadOnlyCollection<int> detailIds, CancellationToken cancellationToken = default)
    {
        try
        {
            var settings = await LoadSettingsAsync(cancellationToken);
            if (!IsDeliveryConfigured(settings))
            {
                return;
            }

            var ids = detailIds.Distinct().ToArray();
            var details = await _dbContext.BorrowingDetails.AsNoTracking()
                .Include(detail => detail.Borrowing).ThenInclude(borrowing => borrowing.Member)
                .Include(detail => detail.BookCopy).ThenInclude(copy => copy.Book)
                .Include(detail => detail.Fine)
                .Where(detail => ids.Contains(detail.Id))
                .ToListAsync(cancellationToken);
            foreach (var detail in details)
            {
                var statusKey = detail.Borrowing.Status == BorrowingStatus.Returned
                    ? "TELEGRAM_BORROW_STATUS_RETURNED"
                    : "TELEGRAM_BORROW_STATUS_ACTIVE";
                var message = Localize("TELEGRAM_RETURNED_MESSAGE",
                    WebUtility.HtmlEncode(detail.Borrowing.Member.FullName),
                    WebUtility.HtmlEncode(detail.BookCopy.Book.Title),
                    FormatDate(detail.ReturnedAtUtc ?? DateTime.UtcNow),
                    _localizer[statusKey].Value);
                await QueueMessageAsync($"return:{detail.Id}", message, cancellationToken);

                if (detail.Fine is { } fine)
                {
                    var fineStatus = fine.AmountPaid >= fine.Amount
                        ? _localizer["TELEGRAM_FINE_STATUS_PAID"].Value
                        : fine.AmountPaid > 0
                            ? _localizer["TELEGRAM_FINE_STATUS_PARTIAL"].Value
                            : _localizer["TELEGRAM_FINE_STATUS_UNPAID"].Value;
                    var librarySettings = await _librarySettingsService.GetLibrarySettingsAsync(cancellationToken);
                    var amount = WebUtility.HtmlEncode($"{fine.Amount:F2} {librarySettings.Currency}");
                    var fineMessage = Localize("TELEGRAM_FINE_MESSAGE",
                        WebUtility.HtmlEncode(detail.Borrowing.Member.FullName),
                        WebUtility.HtmlEncode(detail.BookCopy.Book.Title), amount, fineStatus);
                    await QueueMessageAsync($"fine:{fine.Id}", fineMessage, cancellationToken);
                }
            }
        }
        catch (Exception)
        {
            _logger.LogWarning("A Telegram return or fine notification could not be queued.");
        }
    }

    public async Task QueueMemberRegisteredAsync(int memberId, DateTime registrationDateUtc, CancellationToken cancellationToken = default)
    {
        try
        {
            var settings = await LoadSettingsAsync(cancellationToken);
            if (!IsDeliveryConfigured(settings))
            {
                return;
            }

            var member = await _dbContext.Members.AsNoTracking()
                .SingleOrDefaultAsync(item => item.Id == memberId, cancellationToken);
            if (member is null)
            {
                return;
            }

            var message = Localize("TELEGRAM_MEMBER_REGISTERED_MESSAGE",
                WebUtility.HtmlEncode(member.FullName),
                WebUtility.HtmlEncode(member.MemberNumber),
                FormatDate(registrationDateUtc));
            await QueueMessageAsync($"member:{member.Id}", message, cancellationToken);
        }
        catch (Exception)
        {
            _logger.LogWarning("A Telegram member notification could not be queued.");
        }
    }

    public async Task QueueReservationReadyAsync(int reservationId, CancellationToken cancellationToken = default)
    {
        try
        {
            var settings = await LoadSettingsAsync(cancellationToken);
            if (!IsDeliveryConfigured(settings))
            {
                return;
            }

            var reservation = await _dbContext.Reservations.AsNoTracking()
                .Include(item => item.Member)
                .Include(item => item.Book)
                .SingleOrDefaultAsync(item => item.Id == reservationId && item.Status == ReservationStatus.ReadyForPickup, cancellationToken);
            if (reservation is null)
            {
                return;
            }

            var message = Localize("TELEGRAM_RESERVATION_READY_MESSAGE",
                WebUtility.HtmlEncode(reservation.Member.FullName),
                WebUtility.HtmlEncode(reservation.Book.Title),
                FormatDate(reservation.NotifiedAtUtc ?? DateTime.UtcNow));
            await QueueMessageAsync($"reservation-ready:{reservation.Id}", message, cancellationToken);
        }
        catch (Exception exception)
        {
            _logger.LogWarning("A Telegram reservation-ready notification could not be queued ({ExceptionType}).", exception.GetType().Name);
        }
    }

    public async Task QueueOverdueNotificationsAsync(CancellationToken cancellationToken = default)
    {
        var originalCulture = CultureInfo.CurrentCulture;
        var originalUiCulture = CultureInfo.CurrentUICulture;
        try
        {
            var librarySettings = await _librarySettingsService.GetLibrarySettingsAsync(cancellationToken);
            var cultureName = string.Equals(librarySettings.DefaultLanguage, "km", StringComparison.OrdinalIgnoreCase) ? "km" : "en";
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(cultureName);
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(cultureName);

            var settings = await LoadSettingsAsync(cancellationToken);
            if (!librarySettings.OverdueNotificationsEnabled || !IsDeliveryConfigured(settings))
            {
                return;
            }

            const int batchSize = 100;
            var lastDetailId = 0;
            while (true)
            {
                var now = DateTime.UtcNow;
                var overdueDetails = await _dbContext.BorrowingDetails.AsNoTracking()
                    .Where(detail => detail.Id > lastDetailId && detail.ReturnedAtUtc == null && detail.Borrowing.DueAtUtc < now)
                    .OrderBy(detail => detail.Id)
                    .Take(batchSize)
                    .Select(detail => new
                    {
                        detail.Id,
                        MemberName = detail.Borrowing.Member.FullName,
                        BookTitle = detail.BookCopy.Book.Title,
                        detail.Borrowing.DueAtUtc
                    })
                    .ToListAsync(cancellationToken);
                if (overdueDetails.Count == 0)
                {
                    break;
                }

                foreach (var detail in overdueDetails)
                {
                    var overdueDays = Math.Max(1, (now.Date - detail.DueAtUtc.Date).Days);
                    var message = Localize("TELEGRAM_OVERDUE_MESSAGE",
                        WebUtility.HtmlEncode(detail.MemberName),
                        WebUtility.HtmlEncode(detail.BookTitle),
                        FormatDate(detail.DueAtUtc), overdueDays);
                    await QueueMessageAsync($"overdue:{detail.Id}", message, cancellationToken);
                }

                lastDetailId = overdueDetails[^1].Id;
            }
        }
        catch (Exception)
        {
            _logger.LogWarning("Telegram overdue notifications could not be queued.");
        }
        finally
        {
            CultureInfo.CurrentCulture = originalCulture;
            CultureInfo.CurrentUICulture = originalUiCulture;
        }
    }

    public async Task ProcessPendingNotificationsAsync(CancellationToken cancellationToken = default)
    {
        var settings = await LoadSettingsAsync(cancellationToken);
        var now = DateTime.UtcNow;
        var pending = await _dbContext.TelegramNotificationOutbox
            .Where(item => item.DeliveredAtUtc == null && item.SuppressedAtUtc == null && item.NextAttemptAtUtc <= now)
            .OrderBy(item => item.CreatedAtUtc)
            .Take(20)
            .AsNoTracking()
            .ToListAsync(cancellationToken);

        if (!settings.Enabled || !IsDeliveryConfigured(settings))
        {
            foreach (var item in pending)
            {
                await _dbContext.TelegramNotificationOutbox
                    .Where(candidate => candidate.Id == item.Id && candidate.DeliveredAtUtc == null &&
                                        candidate.SuppressedAtUtc == null && candidate.NextAttemptAtUtc <= now)
                    .ExecuteUpdateAsync(update => update
                        .SetProperty(candidate => candidate.SuppressedAtUtc, now)
                        .SetProperty(candidate => candidate.LastError, "Suppressed while Telegram notifications are disabled or unconfigured."), cancellationToken);
            }

            return;
        }

        foreach (var item in pending)
        {
            var attempt = item.Attempts + 1;
            var leaseUntilUtc = DateTime.UtcNow.AddMinutes(2);
            var claimed = await _dbContext.TelegramNotificationOutbox
                .Where(candidate => candidate.Id == item.Id && candidate.DeliveredAtUtc == null &&
                                    candidate.SuppressedAtUtc == null && candidate.NextAttemptAtUtc <= now)
                .ExecuteUpdateAsync(update => update
                    .SetProperty(candidate => candidate.NextAttemptAtUtc, leaseUntilUtc)
                    .SetProperty(candidate => candidate.Attempts, candidate => candidate.Attempts + 1), cancellationToken);
            if (claimed != 1)
            {
                continue;
            }

            var sent = await SendMessageAsync(settings, item.Message, cancellationToken);
            if (sent)
            {
                var deliveredAtUtc = DateTime.UtcNow;
                await _dbContext.TelegramNotificationOutbox
                    .Where(candidate => candidate.Id == item.Id && candidate.Attempts == attempt &&
                                        candidate.DeliveredAtUtc == null && candidate.SuppressedAtUtc == null)
                    .ExecuteUpdateAsync(update => update
                        .SetProperty(candidate => candidate.DeliveredAtUtc, deliveredAtUtc)
                        .SetProperty(candidate => candidate.LastError, (string?)null), cancellationToken);
            }
            else
            {
                var retryMinutes = Math.Min(360, 1 << Math.Min(attempt - 1, 8));
                var nextAttemptAtUtc = DateTime.UtcNow.AddMinutes(retryMinutes);
                await _dbContext.TelegramNotificationOutbox
                    .Where(candidate => candidate.Id == item.Id && candidate.Attempts == attempt &&
                                        candidate.DeliveredAtUtc == null && candidate.SuppressedAtUtc == null)
                    .ExecuteUpdateAsync(update => update
                        .SetProperty(candidate => candidate.NextAttemptAtUtc, nextAttemptAtUtc)
                        .SetProperty(candidate => candidate.LastError, "Telegram delivery failed; retry scheduled."), cancellationToken);
            }
        }
    }

    private async Task<TelegramSettings> LoadSettingsAsync(CancellationToken cancellationToken)
    {
        var values = await _dbContext.SystemSettings.AsNoTracking()
            .Where(setting => setting.Key == EnabledKey || setting.Key == BotTokenKey || setting.Key == ChatIdKey)
            .ToDictionaryAsync(setting => setting.Key, setting => setting.Value, cancellationToken);
        var externalToken = _configuration["Telegram:BotToken"];
        var savedToken = values.GetValueOrDefault(BotTokenKey);
        var tokenDecryptionFailed = false;
        var token = !string.IsNullOrWhiteSpace(externalToken)
            ? externalToken
            : UnprotectToken(savedToken, out tokenDecryptionFailed);
        var configuredChatId = _configuration["Telegram:ChatId"];
        var savedChatId = values.GetValueOrDefault(ChatIdKey);
        var chatId = string.IsNullOrWhiteSpace(configuredChatId)
            ? savedChatId ?? string.Empty
            : configuredChatId;
        var enabled = bool.TryParse(values.GetValueOrDefault(EnabledKey), out var parsedEnabled) && parsedEnabled;

        return new TelegramSettings
        {
            Enabled = enabled,
            BotToken = token,
            ChatId = chatId.Trim(),
            TokenManagedExternally = !string.IsNullOrWhiteSpace(externalToken),
            ChatIdManagedExternally = !string.IsNullOrWhiteSpace(configuredChatId),
            SavedBotTokenAvailable = !string.IsNullOrWhiteSpace(savedToken),
            SavedChatIdAvailable = !string.IsNullOrWhiteSpace(savedChatId),
            TokenDecryptionFailed = tokenDecryptionFailed
        };
    }

    private void LogTestSettings(TelegramSettings settings, bool includeChatId)
    {
        var tokenSource = settings.TokenManagedExternally
            ? "server configuration"
            : settings.SavedBotTokenAvailable
                ? "SystemSettings table"
                : "missing";
        var chatIdSource = settings.ChatIdManagedExternally
            ? "server configuration"
            : settings.SavedChatIdAvailable
                ? "SystemSettings table"
                : "missing";

        _logger.LogInformation(
            "Telegram {TestAction} settings loaded. Token source: {TokenSource}; token valid: {TokenValid}; token decryption failed: {TokenDecryptionFailed}; chat ID source: {ChatIdSource}; chat ID valid: {ChatIdValid}; notifications enabled: {NotificationsEnabled}. Credential values were not logged.",
            includeChatId ? "test-message" : "connection-test",
            tokenSource,
            IsValidBotToken(settings.BotToken),
            settings.TokenDecryptionFailed,
            includeChatId ? chatIdSource : "not required",
            includeChatId && IsValidChatId(settings.ChatId),
            settings.Enabled);
    }

    private string UnprotectToken(string? protectedToken, out bool decryptionFailed)
    {
        decryptionFailed = false;
        if (string.IsNullOrEmpty(protectedToken))
        {
            return string.Empty;
        }

        try
        {
            return _tokenProtector.Unprotect(protectedToken);
        }
        catch (CryptographicException)
        {
            decryptionFailed = true;
            return string.Empty;
        }
    }

    private void LogUnavailableBotToken(TelegramSettings settings)
    {
        if (settings.TokenDecryptionFailed)
        {
            _logger.LogWarning("Telegram credentials could not be loaded because the saved bot token could not be decrypted. Configure and save a replacement token; no credential values were logged.");
            return;
        }

        _logger.LogWarning("Telegram credentials could not be loaded because no valid bot token is available. Check the saved or server-managed configuration; no credential values were logged.");
    }

    private void SetSetting(IDictionary<string, SystemSetting> existing, string key, string value, string description)
    {
        if (existing.TryGetValue(key, out var setting))
        {
            setting.Value = value;
            setting.Description = description;
            return;
        }

        setting = new SystemSetting { Key = key, Value = value, Description = description };
        _dbContext.SystemSettings.Add(setting);
        existing[key] = setting;
    }

    private async Task<bool> QueueMessageAsync(string eventKey, string message, CancellationToken cancellationToken)
    {
        if (await _dbContext.TelegramNotificationOutbox.AnyAsync(item => item.EventKey == eventKey, cancellationToken))
        {
            return false;
        }

        var notification = new TelegramNotificationOutbox
        {
            EventKey = eventKey,
            Message = message,
            CreatedAtUtc = DateTime.UtcNow,
            NextAttemptAtUtc = DateTime.UtcNow
        };
        _dbContext.TelegramNotificationOutbox.Add(notification);
        try
        {
            await _dbContext.SaveChangesAsync(cancellationToken);
            _dbContext.Entry(notification).State = EntityState.Detached;
            return true;
        }
        catch (DbUpdateException)
        {
            _dbContext.Entry(notification).State = EntityState.Detached;
            if (await _dbContext.TelegramNotificationOutbox.AnyAsync(item => item.EventKey == eventKey, CancellationToken.None))
            {
                return false;
            }

            throw;
        }
    }

    private async Task<bool> SendMessageAsync(TelegramSettings settings, string message, CancellationToken cancellationToken)
    {
        return (await SendMessageWithResultAsync(settings, message, cancellationToken)).Success;
    }

    private async Task<TelegramRequestResult> SendMessageWithResultAsync(TelegramSettings settings, string message, CancellationToken cancellationToken)
    {
        if (!IsValidBotToken(settings.BotToken) || !IsValidChatId(settings.ChatId))
        {
            return new TelegramRequestResult(false, TelegramFailureKind.Settings, "The saved bot token or chat ID is missing or invalid.");
        }

        var requestUri = $"https://api.telegram.org/bot{settings.BotToken}/sendMessage";
        var body = new
        {
            chat_id = settings.ChatId,
            text = message,
            parse_mode = "HTML",
            disable_web_page_preview = true
        };
        return await SendApiRequestAsync(HttpMethod.Post, requestUri, body, "sendMessage", settings.BotToken, cancellationToken);
    }

    private async Task<TelegramRequestResult> SendApiRequestAsync(
        HttpMethod method,
        string requestUri,
        object? body,
        string apiMethod,
        string botToken,
        CancellationToken cancellationToken)
    {
        try
        {
            using var request = new HttpRequestMessage(method, requestUri);
            if (body is not null)
            {
                request.Content = JsonContent.Create(body);
            }

            using var response = await _httpClientFactory.CreateClient(ClientName).SendAsync(request, cancellationToken);
            await using var responseStream = await response.Content.ReadAsStreamAsync(cancellationToken);
            using var document = await JsonDocument.ParseAsync(responseStream, cancellationToken: cancellationToken);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                _logger.LogWarning("Telegram API method {ApiMethod} returned an unexpected JSON response with HTTP status {HttpStatusCode}.", apiMethod, (int)response.StatusCode);
                return new TelegramRequestResult(false, TelegramFailureKind.InvalidResponse, "api.telegram.org returned an unexpected response. Check the application logs and retry.");
            }

            var apiSucceeded = root.TryGetProperty("ok", out var ok) && ok.ValueKind == JsonValueKind.True;
            if (response.IsSuccessStatusCode && apiSucceeded)
            {
                _logger.LogInformation("Telegram API method {ApiMethod} succeeded with HTTP status {HttpStatusCode}.", apiMethod, (int)response.StatusCode);
                return new TelegramRequestResult(true, TelegramFailureKind.None, null);
            }

            int? apiErrorCode = root.TryGetProperty("error_code", out var errorCode) && errorCode.TryGetInt32(out var parsedErrorCode)
                ? parsedErrorCode
                : null;
            var description = root.TryGetProperty("description", out var errorDescription) && errorDescription.ValueKind == JsonValueKind.String
                ? errorDescription.GetString()
                : null;
            var safeDescription = SanitizeErrorDescription(description, botToken);
            var statusCode = (int)response.StatusCode;
            var detail = $"HTTP {statusCode}";
            if (apiErrorCode.HasValue)
            {
                detail += $", Telegram error {apiErrorCode.Value}";
            }
            if (!string.IsNullOrWhiteSpace(safeDescription))
            {
                detail += $": {safeDescription}";
            }

            _logger.LogWarning(
                "Telegram API method {ApiMethod} rejected the request with HTTP status {HttpStatusCode}, Telegram error {TelegramErrorCode}, and description {TelegramErrorDescription}.",
                apiMethod,
                statusCode,
                apiErrorCode,
                safeDescription ?? "No description returned.");
            return new TelegramRequestResult(false, TelegramFailureKind.ApiRejected, detail);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception) when (exception is HttpRequestException or OperationCanceledException)
        {
            _logger.LogWarning("Telegram API method {ApiMethod} could not reach api.telegram.org over HTTPS ({ExceptionType}).", apiMethod, exception.GetType().Name);
            return new TelegramRequestResult(false, TelegramFailureKind.Network, "The application could not reach api.telegram.org over HTTPS. Check DNS, outbound firewall or proxy settings, and retry.");
        }
        catch (Exception exception) when (exception is JsonException or IOException)
        {
            _logger.LogWarning("Telegram API method {ApiMethod} returned an unreadable response ({ExceptionType}).", apiMethod, exception.GetType().Name);
            return new TelegramRequestResult(false, TelegramFailureKind.InvalidResponse, "api.telegram.org responded, but its response could not be read. Check the application logs and retry.");
        }
    }

    private static string? SanitizeErrorDescription(string? description, string botToken)
    {
        if (string.IsNullOrWhiteSpace(description))
        {
            return null;
        }

        var sanitized = new string(description.Where(character => !char.IsControl(character)).ToArray()).Trim();
        if (!string.IsNullOrEmpty(botToken))
        {
            sanitized = sanitized.Replace(botToken, "[redacted]", StringComparison.Ordinal);
        }

        sanitized = System.Text.RegularExpressions.Regex.Replace(
            sanitized,
            @"(?i)(/bot)[0-9]+:[A-Za-z0-9_-]+",
            "$1[redacted]");
        return sanitized.Length <= 300 ? sanitized : sanitized[..300];
    }

    private bool IsDeliveryConfigured(TelegramSettings settings) =>
        settings.Enabled && IsValidBotToken(settings.BotToken) && IsValidChatId(settings.ChatId);

    private static bool IsValidBotToken(string? token) =>
        !string.IsNullOrWhiteSpace(token) && System.Text.RegularExpressions.Regex.IsMatch(token, "^[0-9]+:[A-Za-z0-9_-]{20,}$");

    private static bool IsValidChatId(string? chatId) =>
        !string.IsNullOrWhiteSpace(chatId) && System.Text.RegularExpressions.Regex.IsMatch(chatId, "^(-?[0-9]{1,20}|@[A-Za-z0-9_]{5,32})$");

    private sealed record TelegramRequestResult(bool Success, TelegramFailureKind FailureKind, string? ErrorDescription);

    private string Localize(string key, params object[] arguments) => _localizer[key, arguments].Value;

    private static string FormatDate(DateTime value) => value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
}
