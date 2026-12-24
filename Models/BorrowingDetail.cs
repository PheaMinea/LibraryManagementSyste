namespace LibraryManagementSystem.Models;

public class BorrowingDetail
{
    public int Id { get; set; }
    public int BorrowingId { get; set; }
    public Borrowing Borrowing { get; set; } = null!;
    public int BookCopyId { get; set; }
    public BookCopy BookCopy { get; set; } = null!;
    public DateTime? ReturnedAtUtc { get; set; }
    public Fine? Fine { get; set; }
}