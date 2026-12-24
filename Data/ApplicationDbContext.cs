using LibraryManagementSystem.Models;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace LibraryManagementSystem.Data;

public class ApplicationDbContext : IdentityDbContext<ApplicationUser, ApplicationRole, string>
{
    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options) : base(options)
    {
    }

    public DbSet<Book> Books => Set<Book>();
    public DbSet<Category> Categories => Set<Category>();
    public DbSet<Author> Authors => Set<Author>();
    public DbSet<BookAuthor> BookAuthors => Set<BookAuthor>();
    public DbSet<BookCopy> BookCopies => Set<BookCopy>();
    public DbSet<Member> Members => Set<Member>();
    public DbSet<Borrowing> Borrowings => Set<Borrowing>();
    public DbSet<BorrowingDetail> BorrowingDetails => Set<BorrowingDetail>();
    public DbSet<Reservation> Reservations => Set<Reservation>();
    public DbSet<Fine> Fines => Set<Fine>();
    public DbSet<FinePayment> FinePayments => Set<FinePayment>();
    public DbSet<SystemSetting> SystemSettings => Set<SystemSetting>();
    public DbSet<TelegramNotificationOutbox> TelegramNotificationOutbox => Set<TelegramNotificationOutbox>();
    public DbSet<MemberBookReadingProgress> MemberBookReadingProgress => Set<MemberBookReadingProgress>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.Entity<Book>()
            .HasIndex(book => book.Isbn)
            .IsUnique();
        builder.Entity<Book>()
            .HasOne(book => book.Category)
            .WithMany(category => category.Books)
            .HasForeignKey(book => book.CategoryId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.Entity<Book>()
            .Property(book => book.DigitalFileName)
            .HasMaxLength(64);

        builder.Entity<MemberBookReadingProgress>()
            .HasKey(progress => new { progress.MemberId, progress.BookId });
        builder.Entity<MemberBookReadingProgress>()
            .HasOne(progress => progress.Member)
            .WithMany()
            .HasForeignKey(progress => progress.MemberId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.Entity<MemberBookReadingProgress>()
            .HasOne(progress => progress.Book)
            .WithMany()
            .HasForeignKey(progress => progress.BookId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.Entity<MemberBookReadingProgress>()
            .HasIndex(progress => new { progress.MemberId, progress.LastReadAtUtc });

        builder.Entity<BookAuthor>()
            .HasKey(bookAuthor => new { bookAuthor.BookId, bookAuthor.AuthorId });
        builder.Entity<BookAuthor>()
            .HasOne(bookAuthor => bookAuthor.Book)
            .WithMany(book => book.Authors)
            .HasForeignKey(bookAuthor => bookAuthor.BookId);
        builder.Entity<BookAuthor>()
            .HasOne(bookAuthor => bookAuthor.Author)
            .WithMany(author => author.Books)
            .HasForeignKey(bookAuthor => bookAuthor.AuthorId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Entity<BookCopy>()
            .HasIndex(copy => copy.CopyCode)
            .IsUnique();
        builder.Entity<BookCopy>()
            .HasOne(copy => copy.Book)
            .WithMany(book => book.Copies)
            .HasForeignKey(copy => copy.BookId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Entity<Member>()
            .HasIndex(member => member.MemberNumber)
            .IsUnique();
        builder.Entity<Member>()
            .HasIndex(member => member.ApplicationUserId)
            .IsUnique();
        builder.Entity<Member>()
            .HasOne(member => member.ApplicationUser)
            .WithOne(user => user.Member)
            .HasForeignKey<Member>(member => member.ApplicationUserId)
            .OnDelete(DeleteBehavior.SetNull);
        builder.Entity<Borrowing>()
            .HasOne(borrowing => borrowing.Member)
            .WithMany(member => member.Borrowings)
            .HasForeignKey(borrowing => borrowing.MemberId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.Entity<Borrowing>()
            .HasIndex(borrowing => new { borrowing.MemberId, borrowing.Status });
        builder.Entity<BorrowingDetail>()
            .HasOne(detail => detail.BookCopy)
            .WithMany()
            .HasForeignKey(detail => detail.BookCopyId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.Entity<BorrowingDetail>()
            .HasIndex(detail => new { detail.BookCopyId, detail.ReturnedAtUtc });

        builder.Entity<Reservation>()
            .HasOne(reservation => reservation.Member)
            .WithMany(member => member.Reservations)
            .HasForeignKey(reservation => reservation.MemberId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.Entity<Reservation>()
            .HasOne(reservation => reservation.Book)
            .WithMany()
            .HasForeignKey(reservation => reservation.BookId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.Entity<Reservation>()
            .HasOne(reservation => reservation.BookCopy)
            .WithMany(copy => copy.Reservations)
            .HasForeignKey(reservation => reservation.BookCopyId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.Entity<Reservation>()
            .HasIndex(reservation => new { reservation.BookId, reservation.Status, reservation.ReservedAtUtc });

        builder.Entity<Fine>()
            .HasIndex(fine => fine.BorrowingDetailId)
            .IsUnique();
        builder.Entity<Fine>()
            .Property(fine => fine.Amount)
            .HasPrecision(10, 2);
        builder.Entity<Fine>()
            .Property(fine => fine.AmountPaid)
            .HasPrecision(10, 2);
        builder.Entity<FinePayment>()
            .Property(payment => payment.Amount)
            .HasPrecision(10, 2);
        builder.Entity<FinePayment>()
            .HasOne(payment => payment.Fine)
            .WithMany(fine => fine.Payments)
            .HasForeignKey(payment => payment.FineId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Entity<TelegramNotificationOutbox>()
            .HasIndex(notification => notification.EventKey)
            .IsUnique();
        builder.Entity<TelegramNotificationOutbox>()
            .HasIndex(notification => new { notification.DeliveredAtUtc, notification.SuppressedAtUtc, notification.NextAttemptAtUtc });
    }
}