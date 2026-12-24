using System.ComponentModel.DataAnnotations;
using LibraryManagementSystem.Models;

namespace LibraryManagementSystem.DTOs;

public sealed class MemberInputDto
{
    [Required, StringLength(30)]
    public string MemberNumber { get; set; } = string.Empty;

    [Required, StringLength(150)]
    public string FullName { get; set; } = string.Empty;

    [Required, EmailAddress, StringLength(256)]
    public string Email { get; set; } = string.Empty;

    [Phone, StringLength(30)]
    public string? PhoneNumber { get; set; }

    [StringLength(500)]
    public string? Address { get; set; }

    [Range(1, 50)]
    public int BorrowingLimit { get; set; } = 5;

    public bool IsActive { get; set; } = true;
}

public sealed record MemberDto(int Id, string MemberNumber, string FullName, string Email, string? PhoneNumber,
    string? Address, DateTime JoinedAtUtc, bool IsActive, int BorrowingLimit, int CurrentLoans);

public sealed class MemberStatusInputDto
{
    public bool IsActive { get; set; }
}

public sealed class BorrowingRequestDto
{
    [Range(1, int.MaxValue)]
    public int MemberId { get; set; }

    [MinLength(1)]
    public List<int> BookCopyIds { get; set; } = [];
}

public sealed class ReturnRequestDto
{
    [MinLength(1)]
    public List<int> BorrowingDetailIds { get; set; } = [];
}

public sealed record BorrowingDetailDto(int Id, string BookTitle, string CopyCode, DateTime? ReturnedAtUtc, decimal? FineAmount);

public sealed record BorrowingDto(int Id, int MemberId, string MemberName, DateTime BorrowedAtUtc,
    DateTime DueAtUtc, BorrowingStatus Status, IReadOnlyList<BorrowingDetailDto> Details);

public sealed class BookCopyInputDto
{
    [Range(1, int.MaxValue)]
    public int BookId { get; set; }

    [Required, StringLength(50)]
    public string CopyCode { get; set; } = string.Empty;
}

public sealed record BookCopyDto(int Id, int BookId, string BookTitle, string CopyCode, string Status);

public sealed class ReservationRequestDto
{
    [Range(1, int.MaxValue)]
    public int MemberId { get; set; }

    [Range(1, int.MaxValue)]
    public int BookId { get; set; }
}

public sealed class ReservationCancelDto
{
    [Range(1, int.MaxValue)]
    public int MemberId { get; set; }
}

public sealed record ReservationDto(int Id, int MemberId, string MemberName, int BookId, string BookTitle,
    DateTime ReservedAtUtc, DateTime? NotifiedAtUtc, ReservationStatus Status, string? NotificationMessage);

public sealed class FinePaymentRequestDto
{
    [Range(typeof(decimal), "0.01", "999999999")]
    public decimal Amount { get; set; }

    [StringLength(100)]
    public string? Reference { get; set; }
}

public sealed record FinePaymentDto(int Id, decimal Amount, DateTime PaidAtUtc, string? Reference);

public sealed record FineDto(int Id, int BorrowingDetailId, string MemberName, string BookTitle, string CopyCode,
    decimal Amount, decimal AmountPaid, decimal Balance, DateTime AssessedAtUtc, string? Notes,
    IReadOnlyList<FinePaymentDto> Payments);