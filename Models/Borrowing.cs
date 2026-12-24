using System.ComponentModel.DataAnnotations;

namespace LibraryManagementSystem.Models;

public class Borrowing
{
    public int Id { get; set; }
    public int MemberId { get; set; }
    public Member Member { get; set; } = null!;
    public DateTime BorrowedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime DueAtUtc { get; set; }
    public BorrowingStatus Status { get; set; } = BorrowingStatus.Active;

    [StringLength(450)]
    public string? ProcessedByUserId { get; set; }

    public ICollection<BorrowingDetail> Details { get; set; } = new List<BorrowingDetail>();
}

public enum BorrowingStatus
{
    Active,
    Returned
}