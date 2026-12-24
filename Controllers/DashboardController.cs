using LibraryManagementSystem.Data;
using LibraryManagementSystem.Models;
using LibraryManagementSystem.ViewModels;
using System.Globalization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace LibraryManagementSystem.Controllers;

[Authorize(Roles = "Admin,Librarian,Staff")]
public class DashboardController : Controller
{
    private readonly ApplicationDbContext _dbContext;

    public DashboardController(ApplicationDbContext dbContext) => _dbContext = dbContext;

    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        var now = DateTime.UtcNow;
        var firstMonth = new DateTime(now.Year, now.Month, 1, 0, 0, 0, DateTimeKind.Utc).AddMonths(-11);
        var monthAfterCurrent = firstMonth.AddMonths(12);
        var recentBorrowings = await _dbContext.BorrowingDetails.AsNoTracking()
            .OrderByDescending(detail => detail.Borrowing.BorrowedAtUtc)
            .Take(8)
            .Select(detail => new RecentBorrowingViewModel(
                detail.Borrowing.Member.FullName,
                detail.BookCopy.Book.Title,
                detail.Borrowing.BorrowedAtUtc,
                detail.Borrowing.DueAtUtc,
                detail.ReturnedAtUtc.HasValue ? "Returned" : detail.Borrowing.DueAtUtc < now ? "Overdue" : "Borrowed"))
            .ToListAsync(cancellationToken);

        var monthlyCounts = await _dbContext.Borrowings.AsNoTracking()
            .Where(borrowing => borrowing.BorrowedAtUtc >= firstMonth && borrowing.BorrowedAtUtc < monthAfterCurrent)
            .GroupBy(borrowing => new { borrowing.BorrowedAtUtc.Year, borrowing.BorrowedAtUtc.Month })
            .Select(group => new { group.Key.Year, group.Key.Month, Count = group.Count() })
            .ToDictionaryAsync(item => item.Year * 100 + item.Month, item => item.Count, cancellationToken);

        var categoryDistribution = await _dbContext.Categories.AsNoTracking()
            .OrderByDescending(category => category.Books.Count)
            .ThenBy(category => category.Name)
            .Select(category => new DashboardChartItemViewModel(category.Name, category.Books.Count))
            .ToListAsync(cancellationToken);

        var copyStatuses = await _dbContext.BookCopies.AsNoTracking()
            .GroupBy(copy => copy.Status)
            .Select(group => new { Status = group.Key, Count = group.Count() })
            .ToDictionaryAsync(item => item.Status, item => item.Count, cancellationToken);

        var monthlyBorrowings = Enumerable.Range(0, 12)
            .Select(offset => firstMonth.AddMonths(offset))
            .Select(month => new DashboardChartItemViewModel(
                month.ToString("MMM yy", CultureInfo.InvariantCulture),
                monthlyCounts.GetValueOrDefault(month.Year * 100 + month.Month)))
            .ToList();

        var totalFinePayments = await _dbContext.FinePayments.CountAsync(cancellationToken);
        var finePaymentAmount = await _dbContext.FinePayments.SumAsync(payment => (decimal?)payment.Amount, cancellationToken) ?? 0m;

        var viewModel = new DashboardViewModel
        {
            TotalTitles = await _dbContext.Books.CountAsync(cancellationToken),
            TotalCopies = copyStatuses.Values.Sum(),
            AvailableCopies = copyStatuses.GetValueOrDefault(CopyStatus.Available),
            BorrowedCopies = copyStatuses.GetValueOrDefault(CopyStatus.Borrowed),
            TotalMembers = await _dbContext.Members.CountAsync(cancellationToken),
            ActiveMembers = await _dbContext.Members.CountAsync(member => member.IsActive, cancellationToken),
            OverdueBooks = await _dbContext.BorrowingDetails.CountAsync(detail => detail.ReturnedAtUtc == null && detail.Borrowing.DueAtUtc < now, cancellationToken),
            PendingReservations = await _dbContext.Reservations.CountAsync(reservation => reservation.Status == ReservationStatus.Waiting, cancellationToken),
            TotalFinePayments = totalFinePayments,
            FinePaymentAmount = finePaymentAmount,
            OutstandingFines = await _dbContext.Fines.SumAsync(fine => (decimal?)(fine.Amount - fine.AmountPaid), cancellationToken) ?? 0m,
            RecentBorrowings = recentBorrowings,
            MonthlyBorrowings = monthlyBorrowings,
            CategoryDistribution = categoryDistribution,
            CopyStatusDistribution = Enum.GetValues<CopyStatus>()
                .Select(status => new DashboardChartItemViewModel(status.ToString(), copyStatuses.GetValueOrDefault(status)))
                .ToList()
        };

        return View(viewModel);
    }
}