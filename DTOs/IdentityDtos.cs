using System.ComponentModel.DataAnnotations;

namespace LibraryManagementSystem.DTOs;

public sealed class LoginRequestDto
{
    [Required, EmailAddress]
    public string Email { get; set; } = string.Empty;

    [Required]
    public string Password { get; set; } = string.Empty;

    public bool RememberMe { get; set; }
}

public sealed class CreateUserDto
{
    [Required, StringLength(150)]
    public string DisplayName { get; set; } = string.Empty;

    [Required, EmailAddress, StringLength(256)]
    public string Email { get; set; } = string.Empty;

    [Required, MinLength(12), StringLength(100)]
    public string Password { get; set; } = string.Empty;

    [Required, RegularExpression("^(Admin|Librarian|Staff)$")]
    public string RoleName { get; set; } = "Staff";
}

public sealed class UpdateUserDto
{
    [Required, StringLength(150)]
    public string DisplayName { get; set; } = string.Empty;

    [Required, EmailAddress, StringLength(256)]
    public string Email { get; set; } = string.Empty;

    [Required, RegularExpression("^(Admin|Librarian|Staff)$")]
    public string RoleName { get; set; } = "Staff";
}

public sealed class UserStatusDto
{
    public bool IsActive { get; set; }
}

public sealed record UserDto(string Id, string DisplayName, string Email, IReadOnlyList<string> Roles, bool IsActive);

public sealed record RoleDto(string Name, int UserCount);

public sealed record AuthenticatedUserDto(string Id, string Email, string? DisplayName, IReadOnlyList<string> Roles);