using System.ComponentModel.DataAnnotations;

namespace LibraryManagementSystem.Models;

public class 
    Author
{
    public int Id { get; set; }

    [Required, StringLength(150)]
    public string FullName { get; set; } = string.Empty;

    [StringLength(4000)]
    public string? Biography { get; set; }

    public ICollection<BookAuthor> Books { get; set; } = new List<BookAuthor>();
}