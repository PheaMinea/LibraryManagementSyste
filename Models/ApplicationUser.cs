using Microsoft.AspNetCore.Identity;

namespace LibraryManagementSystem.Models;

public class ApplicationUser : IdentityUser
{
    public string? DisplayName { get; set; }
    public Member? Member { get; set; }
}