using System.ComponentModel.DataAnnotations;

namespace LibraryManagementSystem.Models;

public class Member
{
    public int Id { get; set; }

    [Required, StringLength(30)]
    public string MemberNumber { get; set; } = string.Empty;

    [Required, StringLength(150)]
    public string FullName { get; set; } = string.Empty;

    [Required, EmailAddress, StringLength(256)]
    public string Email { get; set; } = string.Empty;

    [StringLength(255)]
    public string? ApplicationUserId { get; set; }
    public ApplicationUser? ApplicationUser { get; set; }

    [Phone, StringLength(30)]
    public string? PhoneNumber { get; set; }

    [StringLength(500)]
    public string? Address { get; set; }

    public DateTime JoinedAtUtc { get; set; } = DateTime.UtcNow;
    public bool IsActive { get; set; } = true;

    [Range(1, 50)]
    public int BorrowingLimit { get; set; } = 5;

    public ICollection<Borrowing> Borrowings { get; set; } = new List<Borrowing>();
    public ICollection<Reservation> Reservations { get; set; } = new List<Reservation>();
}