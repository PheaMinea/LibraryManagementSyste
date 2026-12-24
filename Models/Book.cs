using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace LibraryManagementSystem.Models;

public class Book
{
    public int Id { get; set; }

    [Required, StringLength(20)]
    public string Isbn { get; set; } = string.Empty;

    [Required, StringLength(200)]
    public string Title { get; set; } = string.Empty;

    [StringLength(2000)]
    public string? Description { get; set; }

    [StringLength(150)]
    public string? Publisher { get; set; }

    [Range(1450, 2100)]
    public int? PublicationYear { get; set; }

    [StringLength(500)]
    public string? CoverImagePath { get; set; }

    [StringLength(64)]
    public string? DigitalFileName { get; set; }
    public long? DigitalFileSizeBytes { get; set; }

    public int CategoryId { get; set; }
    public Category Category { get; set; } = null!;
    public ICollection<BookAuthor> Authors { get; set; } = new List<BookAuthor>();
    public ICollection<BookCopy> Copies { get; set; } = new List<BookCopy>();
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

    [NotMapped]
    public int TotalCopies => Copies.Count;

    [NotMapped]
    public int AvailableCopies => Copies.Count(copy => copy.Status == CopyStatus.Available);
}