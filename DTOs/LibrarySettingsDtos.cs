using System.ComponentModel.DataAnnotations;

namespace LibraryManagementSystem.DTOs;

public sealed class LibrarySettingsInputDto
{
    [Required, StringLength(150)]
    public string LibraryName { get; set; } = string.Empty;

    [StringLength(500)]
    public string? LibraryAddress { get; set; }

    [Range(1, 365)]
    public int BorrowingDurationDays { get; set; }

    [Range(1, 50)]
    public int MaximumBooksPerMember { get; set; }

    [Range(typeof(decimal), "0", "10000")]
    public decimal FineRatePerDay { get; set; }
}

public sealed record LibrarySettingsDto(string LibraryName, string LibraryAddress, int BorrowingDurationDays,
    int MaximumBooksPerMember, decimal FineRatePerDay);

public sealed record OverdueReportDto(int BorrowingDetailId, string MemberName, string BookTitle, string CopyCode,
    DateTime DueAtUtc, int OverdueDays);

public sealed record PopularBookReportDto(int BookId, string Title, string Isbn, int CheckoutCount);

public sealed record AvailableBookReportDto(int BookId, string Title, string Isbn, string CategoryName, int AvailableCopies);

public sealed record FineReportDto(int FineId, string MemberName, string BookTitle, string CopyCode,
    decimal Amount, decimal AmountPaid, decimal Balance, DateTime AssessedAtUtc);

public sealed record CirculationReportDto(int BorrowingId, string MemberName, string BookTitle, string CopyCode,
    DateTime BorrowedAtUtc, DateTime DueAtUtc, DateTime? ReturnedAtUtc);

public sealed record PaymentReportDto(int PaymentId, string MemberName, string BookTitle, decimal Amount, DateTime PaidAtUtc, string? Reference);

public sealed record MemberReportDto(int MemberId, string MemberNumber, string FullName, bool IsActive, int CurrentLoans, decimal OutstandingFines);