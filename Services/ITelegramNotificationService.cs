using LibraryManagementSystem.ViewModels;

namespace LibraryManagementSystem.Services;

public interface ITelegramNotificationService
{
    Task<TelegramSettingsViewModel> GetSettingsStatusAsync(CancellationToken cancellationToken = default);
    Task SaveSettingsAsync(bool enabled, string? botToken, string? chatId, CancellationToken cancellationToken = default);
    Task<TelegramActionResult> TestConnectionAsync(CancellationToken cancellationToken = default);
    Task<TelegramActionResult> SendTestMessageAsync(CancellationToken cancellationToken = default);
    Task<TelegramActionResult> QueueDailySummaryAsync(CancellationToken cancellationToken = default);
    Task QueueBorrowNotificationsAsync(int borrowingId, CancellationToken cancellationToken = default);
    Task QueueReturnNotificationsAsync(IReadOnlyCollection<int> detailIds, CancellationToken cancellationToken = default);
    Task QueueReservationReadyAsync(int reservationId, CancellationToken cancellationToken = default);
    Task QueueMemberRegisteredAsync(int memberId, DateTime registrationDateUtc, CancellationToken cancellationToken = default);
    Task QueueOverdueNotificationsAsync(CancellationToken cancellationToken = default);
    Task ProcessPendingNotificationsAsync(CancellationToken cancellationToken = default);
}

public enum TelegramFailureKind
{
    None,
    Settings,
    Network,
    ApiRejected,
    InvalidResponse
}

public sealed record TelegramActionResult(
    bool Success,
    bool AlreadyQueued = false,
    TelegramFailureKind FailureKind = TelegramFailureKind.None,
    string? ErrorDescription = null);