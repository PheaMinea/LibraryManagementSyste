using System.ComponentModel.DataAnnotations;
using LibraryManagementSystem.DTOs;
using LibraryManagementSystem.Models;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace LibraryManagementSystem.ViewModels;

public sealed class PageViewModel<T>
{
    public IReadOnlyList<T> Items { get; init; } = [];
    public int Page { get; init; }
    public int PageSize { get; init; }
    public int TotalItems { get; init; }
    public string? Search { get; init; }
    public int TotalPages => (int)Math.Ceiling(TotalItems / (double)PageSize);
}

public sealed class PageLinkViewModel
{
    public int Page { get; init; }
    public int TotalPages { get; init; }
    public string? Search { get; init; }
    public string Controller { get; init; } = string.Empty;
    public string Action { get; init; } = "Index";
    public int? CategoryId { get; init; }
    public string? From { get; init; }
    public string? To { get; init; }
    public bool? Unpaid { get; init; }
}

public sealed class BookListItemViewModel
{
    public int Id { get; init; }
    public string Isbn { get; init; } = string.Empty;
    public string Title { get; init; } = string.Empty;
    public string? Publisher { get; init; }
    public int? PublicationYear { get; init; }
    public string? CoverImagePath { get; init; }
    public string CategoryName { get; init; } = string.Empty;
    public string Authors { get; init; } = string.Empty;
    public int TotalCopies { get; init; }
    public int AvailableCopies { get; init; }
}

public sealed class BookFormViewModel
{
    public int Id { get; set; }

    [Required, StringLength(20)]
    [Display(Name = "ISBN")]
    public string Isbn { get; set; } = string.Empty;

    [Required, StringLength(200)]
    public string Title { get; set; } = string.Empty;

    [StringLength(2000)]
    public string? Description { get; set; }

    [StringLength(150)]
    public string? Publisher { get; set; }

    [Range(1450, 2100)]
    [Display(Name = "Publication year")]
    public int? PublicationYear { get; set; }

    [Display(Name = "BOOK_COVER_IMAGE")]
    public IFormFile? CoverImage { get; set; }

    public bool RemoveCoverImage { get; set; }

    public string? CurrentCoverImagePath { get; set; }

    public IFormFile? DigitalPdfFile { get; set; }

    public bool RemoveDigitalPdf { get; set; }

    public string? CurrentDigitalFileName { get; set; }

    public long? CurrentDigitalFileSizeBytes { get; set; }

    public bool CurrentDigitalFileAvailable { get; set; }

    public bool HasDigitalFileMetadata => !string.IsNullOrWhiteSpace(CurrentDigitalFileName);

    public bool HasDigitalEdition => HasDigitalFileMetadata && CurrentDigitalFileAvailable;

    [Range(1, int.MaxValue, ErrorMessage = "Select a category.")]
    [Display(Name = "CATEGORY_FIELD_LABEL")]
    public int CategoryId { get; set; }

    [Display(Name = "AUTHORS_FIELD_LABEL")]
    public List<int> AuthorIds { get; set; } = [];

    public List<SelectListItem> Categories { get; set; } = [];
    public List<SelectListItem> AvailableAuthors { get; set; } = [];
}

public sealed class BookDetailsViewModel
{
    public int Id { get; init; }
    public string Isbn { get; init; } = string.Empty;
    public string Title { get; init; } = string.Empty;
    public string? Description { get; init; }
    public string? Publisher { get; init; }
    public int? PublicationYear { get; init; }
    public string? CoverImagePath { get; init; }
    public string CategoryName { get; init; } = string.Empty;
    public bool HasDigitalEdition { get; init; }
    public long? DigitalFileSizeBytes { get; init; }
    public IReadOnlyList<string> Authors { get; init; } = [];
    public IReadOnlyList<BookCopyViewModel> Copies { get; init; } = [];
}

public sealed class DigitalLibraryIndexViewModel
{
    public IReadOnlyList<DigitalBookListItemViewModel> Books { get; init; } = [];
    public IReadOnlyList<PublicCatalogCategoryViewModel> Categories { get; init; } = [];
    public string? Search { get; init; }
    public int? CategoryId { get; init; }
    public int Page { get; init; }
    public int PageSize { get; init; }
    public int TotalItems { get; init; }
    public int TotalPages => (int)Math.Ceiling(TotalItems / (double)PageSize);
}

public sealed record DigitalBookListItemViewModel(
    int Id,
    string Title,
    string Isbn,
    string? CoverImagePath,
    string CategoryName,
    string AuthorNames,
    bool HasDigitalEdition,
    int? ResumePage,
    DateTime? LastReadAtUtc);

public sealed class DigitalReaderViewModel
{
    public int BookId { get; init; }
    public string Title { get; init; } = string.Empty;
    public string Isbn { get; init; } = string.Empty;
    public string CategoryName { get; init; } = string.Empty;
    public string AuthorNames { get; init; } = string.Empty;
    public int ResumePage { get; init; } = 1;
}

public sealed record BookCopyViewModel(int Id, string CopyCode, string Status);

public sealed class CategoryListItemViewModel
{
    public int Id { get; init; }
    public string Name { get; init; } = string.Empty;
    public string? Description { get; init; }
    public int BookCount { get; init; }
}

public sealed class CategoryFormViewModel
{
    public int Id { get; set; }

    [Required, StringLength(100)]
    [Display(Name = "Category name")]
    public string Name { get; set; } = string.Empty;

    [StringLength(500)]
    public string? Description { get; set; }
}

public sealed class AuthorListItemViewModel
{
    public int Id { get; init; }
    public string FullName { get; init; } = string.Empty;
    public string? Biography { get; init; }
    public int BookCount { get; init; }
}

public sealed class AuthorFormViewModel
{
    public int Id { get; set; }

    [Required, StringLength(150)]
    [Display(Name = "Full name")]
    public string FullName { get; set; } = string.Empty;

    [StringLength(4000)]
    public string? Biography { get; set; }
}

public sealed class AuthorDetailsViewModel
{
    public int Id { get; init; }
    public string FullName { get; init; } = string.Empty;
    public string? Biography { get; init; }
    public IReadOnlyList<(int Id, string Title, string Isbn)> Books { get; init; } = [];
}

public sealed class LoginViewModel
{
    [Required, EmailAddress]
    public string Email { get; set; } = string.Empty;

    [Required, DataType(DataType.Password)]
    public string Password { get; set; } = string.Empty;

    [Display(Name = "Remember me")]
    public bool RememberMe { get; set; }

    public string? ReturnUrl { get; set; }
}

public sealed class DashboardViewModel
{
    public int TotalTitles { get; init; }
    public int TotalCopies { get; init; }
    public int AvailableCopies { get; init; }
    public int BorrowedCopies { get; init; }
    public int TotalMembers { get; init; }
    public int ActiveMembers { get; init; }
    public int OverdueBooks { get; init; }
    public int PendingReservations { get; init; }
    public int TotalFinePayments { get; init; }
    public decimal FinePaymentAmount { get; init; }
    public decimal OutstandingFines { get; init; }
    public IReadOnlyList<RecentBorrowingViewModel> RecentBorrowings { get; init; } = [];
    public IReadOnlyList<DashboardChartItemViewModel> MonthlyBorrowings { get; init; } = [];
    public IReadOnlyList<DashboardChartItemViewModel> CategoryDistribution { get; init; } = [];
    public IReadOnlyList<DashboardChartItemViewModel> CopyStatusDistribution { get; init; } = [];
}

public sealed record RecentBorrowingViewModel(
    string MemberName,
    string BookTitle,
    DateTime BorrowedAtUtc,
    DateTime DueAtUtc,
    string Status);

public sealed record DashboardChartItemViewModel(string Label, int Value);

public sealed class MemberListItemViewModel
{
    public int Id { get; init; }
    public string MemberNumber { get; init; } = string.Empty;
    public string FullName { get; init; } = string.Empty;
    public string Email { get; init; } = string.Empty;
    public bool IsActive { get; init; }
    public int CurrentLoans { get; init; }
}

public sealed class MemberFormViewModel
{
    public int Id { get; set; }

    [Required, StringLength(30)]
    [Display(Name = "Member number")]
    public string MemberNumber { get; set; } = string.Empty;

    [Required, StringLength(150)]
    [Display(Name = "Full name")]
    public string FullName { get; set; } = string.Empty;

    [Required, EmailAddress, StringLength(256)]
    public string Email { get; set; } = string.Empty;

    [Phone, StringLength(30)]
    [Display(Name = "Phone number")]
    public string? PhoneNumber { get; set; }

    [StringLength(500)]
    public string? Address { get; set; }

    [Range(1, 50)]
    [Display(Name = "Borrowing limit")]
    public int BorrowingLimit { get; set; } = 5;

    [Display(Name = "Active member")]
    public bool IsActive { get; set; } = true;
}

public sealed class MemberDetailsViewModel
{
    public int Id { get; init; }
    public string MemberNumber { get; init; } = string.Empty;
    public string FullName { get; init; } = string.Empty;
    public string Email { get; init; } = string.Empty;
    public string? PhoneNumber { get; init; }
    public string? Address { get; init; }
    public DateTime JoinedAtUtc { get; init; }
    public bool IsActive { get; init; }
    public int BorrowingLimit { get; init; }
    public IReadOnlyList<MemberBorrowingItemViewModel> Borrowings { get; init; } = [];
    public IReadOnlyList<MemberFineItemViewModel> Fines { get; init; } = [];
}

public sealed record MemberBorrowingItemViewModel(int Id, string BookTitle, string CopyCode, DateTime BorrowedAtUtc, DateTime DueAtUtc, DateTime? ReturnedAtUtc);

public sealed record MemberFineItemViewModel(int Id, decimal Amount, decimal AmountPaid, DateTime AssessedAtUtc, string? Notes);

public sealed class BorrowingCreateViewModel
{
    [Range(1, int.MaxValue, ErrorMessage = "Select a member.")]
    [Display(Name = "MEMBER_FIELD_LABEL")]
    public int MemberId { get; set; }

    [MinLength(1, ErrorMessage = "Select at least one available book copy.")]
    [Display(Name = "Available copies")]
    public List<int> BookCopyIds { get; set; } = [];

    public List<SelectListItem> Members { get; set; } = [];
    public List<SelectListItem> AvailableCopies { get; set; } = [];
}

public sealed class BorrowingListItemViewModel
{
    public int Id { get; init; }
    public string MemberName { get; init; } = string.Empty;
    public DateTime BorrowedAtUtc { get; init; }
    public DateTime DueAtUtc { get; init; }
    public BorrowingStatus Status { get; init; }
    public int ItemCount { get; init; }
    public int OutstandingItems { get; init; }
}

public sealed class BorrowingDetailsViewModel
{
    public int Id { get; init; }
    public string MemberName { get; init; } = string.Empty;
    public int MemberId { get; init; }
    public DateTime BorrowedAtUtc { get; init; }
    public DateTime DueAtUtc { get; init; }
    public BorrowingStatus Status { get; init; }
    public IReadOnlyList<BorrowingDetailViewModel> Details { get; init; } = [];
}

public sealed record BorrowingDetailViewModel(int Id, string BookTitle, string CopyCode, DateTime? ReturnedAtUtc, Fine? Fine);

public sealed class ReservationCreateViewModel
{
    [Range(1, int.MaxValue, ErrorMessage = "Select a member.")]
    public int MemberId { get; set; }

    [Range(1, int.MaxValue, ErrorMessage = "Select a book.")]
    public int BookId { get; set; }

    public List<SelectListItem> Members { get; set; } = [];
    public List<SelectListItem> Books { get; set; } = [];
}

public sealed class ReservationListItemViewModel
{
    public int Id { get; init; }
    public string MemberName { get; init; } = string.Empty;
    public string MemberNumber { get; init; } = string.Empty;
    public string BookTitle { get; init; } = string.Empty;
    public DateTime ReservedAtUtc { get; init; }
    public ReservationStatus Status { get; init; }
    public string? NotificationMessage { get; init; }
}

public sealed class ReservationDetailsViewModel
{
    public Reservation Reservation { get; init; } = null!;
    public int TotalCopies { get; init; }
    public int AvailableCopies { get; init; }
    public int BorrowedCopies { get; init; }
    public int UnavailableCopies { get; init; }
}

public sealed class FineListItemViewModel
{
    public int Id { get; init; }
    public string MemberName { get; init; } = string.Empty;
    public string BookTitle { get; init; } = string.Empty;
    public string CopyCode { get; init; } = string.Empty;
    public decimal Amount { get; init; }
    public decimal AmountPaid { get; init; }
    public DateTime AssessedAtUtc { get; init; }
}

public sealed class FineDetailsViewModel
{
    public int Id { get; init; }
    public int BorrowingDetailId { get; init; }
    public string MemberName { get; init; } = string.Empty;
    public string BookTitle { get; init; } = string.Empty;
    public string CopyCode { get; init; } = string.Empty;
    public decimal Amount { get; init; }
    public decimal AmountPaid { get; init; }
    public DateTime AssessedAtUtc { get; init; }
    public string? Notes { get; init; }
    public IReadOnlyList<FinePaymentDto> Payments { get; init; } = [];
}

public sealed class FinePaymentViewModel
{
    public int FineId { get; set; }

    [Range(typeof(decimal), "0.01", "999999999", ErrorMessage = "Enter a payment greater than zero.")]
    [Display(Name = "Amount received")]
    public decimal Amount { get; set; }

    [StringLength(100)]
    [Display(Name = "Receipt/reference")]
    public string? Reference { get; set; }

    public decimal Balance { get; set; }
    public string MemberName { get; set; } = string.Empty;
    public string BookTitle { get; set; } = string.Empty;
}

public sealed class LibrarySettingsFormViewModel
{
    [Required, StringLength(150)]
    [Display(Name = "Library name")]
    public string LibraryName { get; set; } = string.Empty;

    [StringLength(500)]
    public string? LibraryLogoPath { get; set; }

    public IFormFile? LogoFile { get; set; }

    public bool RemoveLibraryLogo { get; set; }

    [StringLength(500)]
    [Display(Name = "Library address")]
    public string? LibraryAddress { get; set; }

    [StringLength(30)]
    [Display(Name = "Phone number")]
    public string? LibraryPhoneNumber { get; set; }

    [EmailAddress, StringLength(256)]
    [Display(Name = "Contact email")]
    public string? LibraryEmail { get; set; }

    [Url, StringLength(300)]
    [Display(Name = "Website")]
    public string? LibraryWebsite { get; set; }

    [StringLength(300)]
    [Display(Name = "Opening hours")]
    public string? LibraryOpeningHours { get; set; }

    [Range(1, 365)]
    [Display(Name = "Borrowing duration (days)")]
    public int BorrowingDurationDays { get; set; }

    [Range(1, 50)]
    [Display(Name = "Maximum books per member")]
    public int MaximumBooksPerMember { get; set; }

    [Range(typeof(decimal), "0", "10000")]
    [Display(Name = "Fine per overdue day")]
    public decimal FineRatePerDay { get; set; }

    [Range(0, 20)]
    [Display(Name = "Maximum renewal count")]
    public int MaximumRenewalCount { get; set; }

    [Display(Name = "Enable book renewal")]
    public bool BookRenewalEnabled { get; set; }

    [Display(Name = "Enable book reservation")]
    public bool BookReservationEnabled { get; set; }

    [Display(Name = "Enable overdue notifications")]
    public bool OverdueNotificationsEnabled { get; set; }

    [Display(Name = "Enable borrowing reminders")]
    public bool BorrowingRemindersEnabled { get; set; }

    [Range(0, 30)]
    [Display(Name = "Reminder days before due date")]
    public int ReminderDaysBeforeDue { get; set; }

    [Required, RegularExpression("^(en|km)$")]
    [Display(Name = "Default language")]
    public string DefaultLanguage { get; set; } = "en";

    [Required, RegularExpression("^[A-Z]{3}$")]
    [Display(Name = "Currency code")]
    public string Currency { get; set; } = "USD";

    [Required, StringLength(50)]
    [CustomValidation(typeof(LibrarySettingsFormViewModel), nameof(ValidateDateFormat))]
    [Display(Name = "Date format")]
    public string DateFormat { get; set; } = "yyyy-MM-dd";

    [Required, StringLength(100)]
    [CustomValidation(typeof(LibrarySettingsFormViewModel), nameof(ValidateTimeZone))]
    [Display(Name = "Time zone")]
    public string TimeZone { get; set; } = "UTC";

    public TelegramSettingsViewModel TelegramSettings { get; set; } = new();
    public string AdminDisplayName { get; set; } = string.Empty;
    public string AdminEmail { get; set; } = string.Empty;
    public string AdminRole { get; set; } = "Admin";

    public static ValidationResult? ValidateDateFormat(string? value, ValidationContext context)
    {
        try
        {
            _ = DateTime.UtcNow.ToString(value, System.Globalization.CultureInfo.InvariantCulture);
            return ValidationResult.Success;
        }
        catch (FormatException)
        {
            return new ValidationResult("Enter a valid .NET date format string.");
        }
    }

    public static ValidationResult? ValidateTimeZone(string? value, ValidationContext context)
    {
        try
        {
            _ = TimeZoneInfo.FindSystemTimeZoneById(value ?? string.Empty);
            return ValidationResult.Success;
        }
        catch (TimeZoneNotFoundException)
        {
            return new ValidationResult("Select a valid system time zone.");
        }
        catch (InvalidTimeZoneException)
        {
            return new ValidationResult("Select a valid system time zone.");
        }
    }
}

public sealed class UserListItemViewModel
{
    public string Id { get; init; } = string.Empty;
    public string DisplayName { get; init; } = string.Empty;
    public string Email { get; init; } = string.Empty;
    public string RoleName { get; init; } = string.Empty;
    public bool IsActive { get; init; }
}

public sealed class UserCreateViewModel
{
    [Required, StringLength(150)]
    [Display(Name = "Display name")]
    public string DisplayName { get; set; } = string.Empty;

    [Required, EmailAddress, StringLength(256)]
    public string Email { get; set; } = string.Empty;

    [Required, MinLength(12), DataType(DataType.Password)]
    public string Password { get; set; } = string.Empty;

    [Required, RegularExpression("^(Admin|Librarian|Staff)$")]
    [Display(Name = "Library role")]
    public string RoleName { get; set; } = "Staff";

    public List<SelectListItem> Roles { get; set; } = [];
}

public sealed class UserEditViewModel
{
    [Required]
    public string Id { get; set; } = string.Empty;

    [Required, StringLength(150)]
    [Display(Name = "Display name")]
    public string DisplayName { get; set; } = string.Empty;

    [Required, EmailAddress, StringLength(256)]
    public string Email { get; set; } = string.Empty;

    [Required, RegularExpression("^(Admin|Librarian|Staff)$")]
    [Display(Name = "Library role")]
    public string RoleName { get; set; } = "Staff";

    public bool IsActive { get; set; }
    public List<SelectListItem> Roles { get; set; } = [];
}

public sealed record RoleListItemViewModel(string Name, int UserCount);

public sealed record OverdueReportRow(int BorrowingDetailId, string MemberName, string BookTitle, string CopyCode, DateTime DueAtUtc, int OverdueDays);

public sealed record PopularBookReportRow(int BookId, string Title, string Isbn, int CheckoutCount);

public sealed record AvailableBookReportRow(int BookId, string Title, string Isbn, string CategoryName, int AvailableCopies);

public sealed record FineReportRow(int FineId, string MemberName, string BookTitle, string CopyCode, decimal Amount, decimal AmountPaid, DateTime AssessedAtUtc);

public sealed record CirculationReportRow(int BorrowingId, string MemberName, string BookTitle, string CopyCode,
    DateTime BorrowedAtUtc, DateTime DueAtUtc, DateTime? ReturnedAtUtc);

public sealed record PaymentReportRow(int PaymentId, string MemberName, string BookTitle, decimal Amount, DateTime PaidAtUtc, string? Reference);

public sealed record MemberReportRow(int MemberId, string MemberNumber, string FullName, bool IsActive, int CurrentLoans, decimal OutstandingFines);

public sealed class ReportsOverviewViewModel
{
    public int TotalTitles { get; init; }
    public int AvailableCopies { get; init; }
    public int OverdueCopies { get; init; }
    public int ActiveMembers { get; init; }
    public decimal OutstandingFines { get; init; }
    public IReadOnlyList<PopularBookReportRow> PopularBooks { get; init; } = [];
}