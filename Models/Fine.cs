using System.ComponentModel.DataAnnotations;

namespace LibraryManagementSystem.Models;

public class Fine
{
    public int Id { get; set; }
    public int BorrowingDetailId { get; set; }
    public BorrowingDetail BorrowingDetail { get; set; } = null!;
    public decimal Amount { get; set; }
    public decimal AmountPaid { get; set; }
    public DateTime AssessedAtUtc { get; set; } = DateTime.UtcNow;

    [StringLength(500)]
    public string? Notes { get; set; }

    public ICollection<FinePayment> Payments { get; set; } = new List<FinePayment>();
}