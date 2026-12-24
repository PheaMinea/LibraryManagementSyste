using System.ComponentModel.DataAnnotations;

namespace LibraryManagementSystem.Models;

public class FinePayment
{
    public int Id { get; set; }
    public int FineId { get; set; }
    public Fine Fine { get; set; } = null!;
    public decimal Amount { get; set; }
    public DateTime PaidAtUtc { get; set; } = DateTime.UtcNow;

    [StringLength(100)]
    public string? Reference { get; set; }

    [StringLength(450)]
    public string? ReceivedByUserId { get; set; }
}