using System.ComponentModel.DataAnnotations;

namespace LibraryManagementSystem.ViewModels;

public sealed class TelegramSettingsViewModel
{
    [Display(Name = "Enable Telegram notifications")]
    public bool Enabled { get; set; }

    [StringLength(100)]
    [RegularExpression("^[0-9]+:[A-Za-z0-9_-]{20,}$", ErrorMessage = "Enter a valid Telegram bot token.")]
    [Display(Name = "Bot token")]
    public string? BotToken { get; set; }

    [StringLength(128)]
    [RegularExpression("^(-?[0-9]{1,20}|@[A-Za-z0-9_]{5,32})$", ErrorMessage = "Enter a valid Telegram chat ID.")]
    [Display(Name = "Chat ID")]
    public string? ChatId { get; set; }

    public bool HasBotToken { get; set; }
    public bool TokenManagedExternally { get; set; }
    public string StatusKey { get; set; } = "TELEGRAM_STATUS_INCOMPLETE";
}