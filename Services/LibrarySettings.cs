namespace LibraryManagementSystem.Services;

public class LibrarySettings
{
    public string LibraryName { get; set; } = "Northstar Library";
    public string? LibraryLogoPath { get; set; }
    public string LibraryAddress { get; set; } = "";
    public string LibraryPhoneNumber { get; set; } = "";
    public string LibraryEmail { get; set; } = "";
    public string LibraryWebsite { get; set; } = "";
    public string LibraryOpeningHours { get; set; } = "";
    public int BorrowingDurationDays { get; set; } = 14;
    public int MaximumBooksPerMember { get; set; } = 5;
    public decimal FineRatePerDay { get; set; } = 0.50m;
    public int MaximumRenewalCount { get; set; } = 2;
    public bool BookRenewalEnabled { get; set; } = true;
    public bool BookReservationEnabled { get; set; } = true;
    public bool OverdueNotificationsEnabled { get; set; } = true;
    public bool BorrowingRemindersEnabled { get; set; } = true;
    public int ReminderDaysBeforeDue { get; set; } = 2;
    public string DefaultLanguage { get; set; } = "en";
    public string Currency { get; set; } = "USD";
    public string DateFormat { get; set; } = "yyyy-MM-dd";
    public string TimeZone { get; set; } = "UTC";
}