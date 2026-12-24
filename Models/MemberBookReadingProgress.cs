namespace LibraryManagementSystem.Models;

public sealed class MemberBookReadingProgress
{
    public int MemberId { get; set; }
    public Member Member { get; set; } = null!;
    public int BookId { get; set; }
    public Book Book { get; set; } = null!;
    public int PageNumber { get; set; } = 1;
    public DateTime LastReadAtUtc { get; set; } = DateTime.UtcNow;
}
