using System.ComponentModel.DataAnnotations;

namespace LibraryManagementSystem.Models;

public sealed class TelegramNotificationOutbox
{
    public long Id { get; set; }

    [Required, StringLength(160)]
    public string EventKey { get; set; } = string.Empty;

    [Required]
    public string Message { get; set; } = string.Empty;

    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime NextAttemptAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime? DeliveredAtUtc { get; set; }
    public DateTime? SuppressedAtUtc { get; set; }
    public int Attempts { get; set; }

    [StringLength(100)]
    public string? LastError { get; set; }
}