using System.ComponentModel.DataAnnotations;

namespace LibraryManagementSystem.DTOs;

public sealed class BookInputDto
{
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

    [Range(1, int.MaxValue)]
    public int CategoryId { get; set; }

    public List<int> AuthorIds { get; set; } = [];
}

public sealed class CategoryInputDto
{
    [Required, StringLength(100)]
    public string Name { get; set; } = string.Empty;

    [StringLength(500)]
    public string? Description { get; set; }
}

public sealed class AuthorInputDto
{
    [Required, StringLength(150)]
    public string FullName { get; set; } = string.Empty;

    [StringLength(4000)]
    public string? Biography { get; set; }
}