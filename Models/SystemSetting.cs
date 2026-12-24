using System.ComponentModel.DataAnnotations;

namespace LibraryManagementSystem.Models;

public class SystemSetting
{
    [Key, StringLength(100)]
    public string Key { get; set; } = string.Empty;

    [Required, StringLength(1000)]
    public string Value { get; set; } = string.Empty;

    [StringLength(300)]
    public string? Description { get; set; }
}