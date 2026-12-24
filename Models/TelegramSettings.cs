namespace LibraryManagementSystem.Models;

public sealed class TelegramSettings
{
    public bool Enabled { get; set; }
    public string BotToken { get; set; } = string.Empty;
    public string ChatId { get; set; } = string.Empty;
    public bool TokenManagedExternally { get; set; }
    public bool ChatIdManagedExternally { get; set; }
    public bool SavedBotTokenAvailable { get; set; }
    public bool SavedChatIdAvailable { get; set; }
    public bool TokenDecryptionFailed { get; set; }
}