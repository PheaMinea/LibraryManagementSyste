using System.ComponentModel.DataAnnotations;

namespace LibraryManagementSystem.Models;

public class BookCopy
{
    public int Id { get; set; }
    public int BookId { get; set; }
    public Book Book { get; set; } = null!;

    [Required, StringLength(50)]
    public string CopyCode { get; set; } = string.Empty;

    public CopyStatus Status { get; set; } = CopyStatus.Available;
    public ICollection<Reservation> Reservations { get; set; } = new List<Reservation>();
}

public enum CopyStatus
{
    Available,
    Borrowed,
    Reserved,
    Withdrawn
}