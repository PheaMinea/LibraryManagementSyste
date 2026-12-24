using System.ComponentModel.DataAnnotations;

namespace LibraryManagementSystem.Models;

public class Reservation
{
    public int Id { get; set; }
    public int MemberId { get; set; }
    public Member Member { get; set; } = null!;
    public int BookId { get; set; }
    public Book Book { get; set; } = null!;
    public int? BookCopyId { get; set; }
    public BookCopy? BookCopy { get; set; }
    public DateTime ReservedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime? NotifiedAtUtc { get; set; }
    public ReservationStatus Status { get; set; } = ReservationStatus.Waiting;

    [StringLength(1000)]
    public string? NotificationMessage { get; set; }
}

public enum ReservationStatus
{
    Waiting,
    ReadyForPickup,
    Fulfilled,
    Cancelled,
    Expired
}