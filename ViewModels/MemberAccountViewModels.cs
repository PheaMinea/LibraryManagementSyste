using System.ComponentModel.DataAnnotations;

namespace LibraryManagementSystem.ViewModels;

public sealed class MemberRegistrationViewModel
{
    [Required, StringLength(150)]
    [Display(Name = "Full name")]
    public string FullName { get; set; } = string.Empty;

    [Required, EmailAddress, StringLength(256)]
    public string Email { get; set; } = string.Empty;

    [Required, MinLength(12), DataType(DataType.Password)]
    public string Password { get; set; } = string.Empty;

    [Required, DataType(DataType.Password)]
    [Compare(nameof(Password), ErrorMessage = "The password and confirmation do not match.")]
    [Display(Name = "Confirm password")]
    public string ConfirmPassword { get; set; } = string.Empty;
}

public sealed class PublicCatalogIndexViewModel
{
    public IReadOnlyList<PublicCatalogBookViewModel> Books { get; init; } = [];
    public IReadOnlyList<PublicCatalogCategoryViewModel> Categories { get; init; } = [];
    public string? Search { get; init; }
    public int? CategoryId { get; init; }
    public int Page { get; init; }
    public int PageSize { get; init; }
    public int TotalItems { get; init; }
    public int TotalPages => (int)Math.Ceiling(TotalItems / (double)PageSize);
}

public sealed record PublicCatalogCategoryViewModel(int Id, string Name);

public sealed record PublicCatalogBookViewModel(
    int Id,
    string Isbn,
    string Title,
    string? CoverImagePath,
    string CategoryName,
    string AuthorNames,
    int? PublicationYear,
    int AvailableCopies,
    int TotalCopies,
    bool HasDigitalEdition);

public sealed class PublicBookDetailsViewModel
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
    public IReadOnlyList<string> Authors { get; init; } = [];
    public int AvailableCopies { get; init; }
    public int TotalCopies { get; init; }
}

public sealed class MemberDashboardViewModel
{
    public string FullName { get; init; } = string.Empty;
    public string MemberNumber { get; init; } = string.Empty;
    public int ActiveBorrowings { get; init; }
    public int ActiveReservations { get; init; }
    public decimal OutstandingFines { get; init; }
    public IReadOnlyList<MemberBorrowingViewModel> RecentBorrowings { get; init; } = [];
    public IReadOnlyList<MemberReservationViewModel> Reservations { get; init; } = [];
    public IReadOnlyList<MemberFineViewModel> RecentFines { get; init; } = [];
    public IReadOnlyList<MemberContinueReadingViewModel> ContinueReading { get; init; } = [];
}

public sealed record MemberContinueReadingViewModel(
    int BookId,
    string BookTitle,
    string? CoverImagePath,
    string CategoryName,
    int PageNumber,
    DateTime LastReadAtUtc);

public sealed class MemberHistoryViewModel
{
    public string FullName { get; init; } = string.Empty;
    public IReadOnlyList<MemberBorrowingViewModel> Borrowings { get; init; } = [];
}

public sealed record MemberBorrowingViewModel(
    string BookTitle,
    string CopyCode,
    DateTime BorrowedAtUtc,
    DateTime DueAtUtc,
    DateTime? ReturnedAtUtc,
    string Status);

public sealed record MemberReservationViewModel(
    int Id,
    int BookId,
    string BookTitle,
    DateTime ReservedAtUtc,
    string Status,
    DateTime? NotifiedAtUtc,
    string? NotificationMessage,
    bool CanCancel);

public sealed record MemberFineViewModel(
    string BookTitle,
    decimal Amount,
    decimal AmountPaid,
    DateTime AssessedAtUtc)
{
    public decimal Balance => Math.Max(0, Amount - AmountPaid);
}