using LibraryManagementSystem.Data;
using LibraryManagementSystem.Models;
using LibraryManagementSystem.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace LibraryManagementSystem.Controllers;

[Authorize(Roles = "Admin,Librarian")]
public class ReportsController : Controller
{
    private readonly ApplicationDbContext _dbContext;

    public ReportsController(ApplicationDbContext dbContext) => _dbContext = dbContext;

    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        var now = DateTime.UtcNow;
        var popular = await _dbContext.BorrowingDetails.AsNoTracking()
            .GroupBy(detail => new { detail.BookCopy.BookId, detail.BookCopy.Book.Title, detail.BookCopy.Book.Isbn })
            .OrderByDescending(group => group.Count()).ThenBy(group => group.Key.Title).Take(5)
            .Select(group => new { group.Key.BookId, group.Key.Title, group.Key.Isbn, Count = group.Count() })
            .ToListAsync(cancellationToken);
        return View(new ReportsOverviewViewModel
        {
            TotalTitles = await _dbContext.Books.CountAsync(cancellationToken),
            AvailableCopies = await _dbContext.BookCopies.CountAsync(copy => copy.Status == CopyStatus.Available, cancellationToken),
            OverdueCopies = await _dbContext.BorrowingDetails.CountAsync(detail => detail.ReturnedAtUtc == null && detail.Borrowing.DueAtUtc < now, cancellationToken),
            ActiveMembers = await _dbContext.Members.CountAsync(member => member.IsActive, cancellationToken),
            OutstandingFines = await _dbContext.Fines.SumAsync(fine => (decimal?)(fine.Amount - fine.AmountPaid), cancellationToken) ?? 0m,
            PopularBooks = popular.Select(row => new PopularBookReportRow(row.BookId, row.Title, row.Isbn, row.Count)).ToList()
        });
    }

    public async Task<IActionResult> Overdue(int page = 1, CancellationToken cancellationToken = default)
    {
        const int pageSize = 25;
        page = Math.Max(1, page);
        var now = DateTime.UtcNow;
        var query = _dbContext.BorrowingDetails.AsNoTracking()
            .Include(detail => detail.Borrowing).ThenInclude(borrowing => borrowing.Member)
            .Include(detail => detail.BookCopy).ThenInclude(copy => copy.Book)
            .Where(detail => detail.ReturnedAtUtc == null && detail.Borrowing.DueAtUtc < now);
        var total = await query.CountAsync(cancellationToken);
        var rows = await query.OrderBy(detail => detail.Borrowing.DueAtUtc).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(cancellationToken);
        return View(new PageViewModel<OverdueReportRow>
        {
            Items = rows.Select(detail => new OverdueReportRow(detail.Id, detail.Borrowing.Member.FullName,
                detail.BookCopy.Book.Title, detail.BookCopy.CopyCode, detail.Borrowing.DueAtUtc,
                Math.Max(0, (now.Date - detail.Borrowing.DueAtUtc.Date).Days))).ToList(),
            Page = page,
            PageSize = pageSize,
            TotalItems = total
        });
    }

    public async Task<IActionResult> PopularBooks(int page = 1, CancellationToken cancellationToken = default)
    {
        const int pageSize = 25;
        page = Math.Max(1, page);
        var groups = _dbContext.BorrowingDetails.AsNoTracking()
            .GroupBy(detail => new { detail.BookCopy.BookId, detail.BookCopy.Book.Title, detail.BookCopy.Book.Isbn });
        var total = await groups.CountAsync(cancellationToken);
        var rows = await groups.OrderByDescending(group => group.Count()).ThenBy(group => group.Key.Title)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .Select(group => new { group.Key.BookId, group.Key.Title, group.Key.Isbn, Count = group.Count() })
            .ToListAsync(cancellationToken);
        return View(new PageViewModel<PopularBookReportRow>
        {
            Items = rows.Select(row => new PopularBookReportRow(row.BookId, row.Title, row.Isbn, row.Count)).ToList(),
            Page = page,
            PageSize = pageSize,
            TotalItems = total
        });
    }

    public async Task<IActionResult> AvailableBooks(int page = 1, CancellationToken cancellationToken = default)
    {
        const int pageSize = 25;
        page = Math.Max(1, page);
        var groups = _dbContext.BookCopies.AsNoTracking().Where(copy => copy.Status == CopyStatus.Available)
            .GroupBy(copy => new { copy.BookId, copy.Book.Title, copy.Book.Isbn, CategoryName = copy.Book.Category.Name });
        var total = await groups.CountAsync(cancellationToken);
        var rows = await groups.OrderBy(group => group.Key.Title).Skip((page - 1) * pageSize).Take(pageSize)
            .Select(group => new { group.Key.BookId, group.Key.Title, group.Key.Isbn, group.Key.CategoryName, Count = group.Count() })
            .ToListAsync(cancellationToken);
        return View(new PageViewModel<AvailableBookReportRow>
        {
            Items = rows.Select(row => new AvailableBookReportRow(row.BookId, row.Title, row.Isbn, row.CategoryName, row.Count)).ToList(),
            Page = page,
            PageSize = pageSize,
            TotalItems = total
        });
    }

    public async Task<IActionResult> Fines(bool unpaid = false, int page = 1, CancellationToken cancellationToken = default)
    {
        const int pageSize = 25;
        page = Math.Max(1, page);
        var query = _dbContext.Fines.AsNoTracking()
            .Include(fine => fine.BorrowingDetail).ThenInclude(detail => detail.Borrowing).ThenInclude(borrowing => borrowing.Member)
            .Include(fine => fine.BorrowingDetail).ThenInclude(detail => detail.BookCopy).ThenInclude(copy => copy.Book)
            .AsQueryable();
        if (unpaid)
        {
            query = query.Where(fine => fine.AmountPaid < fine.Amount);
        }

        var total = await query.CountAsync(cancellationToken);
        var rows = await query.OrderByDescending(fine => fine.AssessedAtUtc).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(cancellationToken);
        ViewBag.Unpaid = unpaid;
        return View(new PageViewModel<FineReportRow>
        {
            Items = rows.Select(fine => new FineReportRow(fine.Id, fine.BorrowingDetail.Borrowing.Member.FullName,
                fine.BorrowingDetail.BookCopy.Book.Title, fine.BorrowingDetail.BookCopy.CopyCode,
                fine.Amount, fine.AmountPaid, fine.AssessedAtUtc)).ToList(),
            Page = page,
            PageSize = pageSize,
            TotalItems = total
        });
    }

    public Task<IActionResult> Borrowings(DateTime? from, DateTime? to, int page = 1, CancellationToken cancellationToken = default) =>
        CirculationAsync(from, to, false, page, cancellationToken);

    public Task<IActionResult> Returns(DateTime? from, DateTime? to, int page = 1, CancellationToken cancellationToken = default) =>
        CirculationAsync(from, to, true, page, cancellationToken);

    public async Task<IActionResult> Payments(DateTime? from, DateTime? to, int page = 1, CancellationToken cancellationToken = default)
    {
        const int pageSize = 25;
        page = Math.Max(1, page);
        var query = _dbContext.FinePayments.AsNoTracking()
            .Include(payment => payment.Fine).ThenInclude(fine => fine.BorrowingDetail).ThenInclude(detail => detail.Borrowing).ThenInclude(borrowing => borrowing.Member)
            .Include(payment => payment.Fine).ThenInclude(fine => fine.BorrowingDetail).ThenInclude(detail => detail.BookCopy).ThenInclude(copy => copy.Book)
            .AsQueryable();
        if (from.HasValue)
        {
            query = query.Where(payment => payment.PaidAtUtc >= from.Value.Date);
        }

        if (to.HasValue)
        {
            query = query.Where(payment => payment.PaidAtUtc < to.Value.Date.AddDays(1));
        }

        var total = await query.CountAsync(cancellationToken);
        var rows = await query.OrderByDescending(payment => payment.PaidAtUtc).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(cancellationToken);
        ViewBag.From = from?.ToString("yyyy-MM-dd");
        ViewBag.To = to?.ToString("yyyy-MM-dd");
        return View(new PageViewModel<PaymentReportRow>
        {
            Items = rows.Select(payment => new PaymentReportRow(payment.Id,
                payment.Fine.BorrowingDetail.Borrowing.Member.FullName,
                payment.Fine.BorrowingDetail.BookCopy.Book.Title,
                payment.Amount, payment.PaidAtUtc, payment.Reference)).ToList(),
            Page = page,
            PageSize = pageSize,
            TotalItems = total
        });
    }

    public async Task<IActionResult> Members(int page = 1, CancellationToken cancellationToken = default)
    {
        const int pageSize = 25;
        page = Math.Max(1, page);
        var total = await _dbContext.Members.CountAsync(cancellationToken);
        var rows = await _dbContext.Members.AsNoTracking().OrderBy(member => member.FullName)
            .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(cancellationToken);
        var data = new List<MemberReportRow>(rows.Count);
        foreach (var member in rows)
        {
            var loans = await _dbContext.BorrowingDetails.CountAsync(detail => detail.Borrowing.MemberId == member.Id && detail.ReturnedAtUtc == null, cancellationToken);
            var balance = await _dbContext.Fines.Where(fine => fine.BorrowingDetail.Borrowing.MemberId == member.Id)
                .SumAsync(fine => (decimal?)(fine.Amount - fine.AmountPaid), cancellationToken) ?? 0m;
            data.Add(new MemberReportRow(member.Id, member.MemberNumber, member.FullName, member.IsActive, loans, balance));
        }

        return View(new PageViewModel<MemberReportRow> { Items = data, Page = page, PageSize = pageSize, TotalItems = total });
    }

    private async Task<IActionResult> CirculationAsync(DateTime? from, DateTime? to, bool returnedOnly, int page, CancellationToken cancellationToken)
    {
        const int pageSize = 25;
        page = Math.Max(1, page);
        var query = _dbContext.BorrowingDetails.AsNoTracking()
            .Include(detail => detail.Borrowing).ThenInclude(borrowing => borrowing.Member)
            .Include(detail => detail.BookCopy).ThenInclude(copy => copy.Book)
            .AsQueryable();
        if (returnedOnly)
        {
            query = query.Where(detail => detail.ReturnedAtUtc != null);
        }

        if (from.HasValue)
        {
            var start = from.Value.Date;
            query = query.Where(detail => (returnedOnly ? detail.ReturnedAtUtc : detail.Borrowing.BorrowedAtUtc) >= start);
        }

        if (to.HasValue)
        {
            var end = to.Value.Date.AddDays(1);
            query = query.Where(detail => (returnedOnly ? detail.ReturnedAtUtc : detail.Borrowing.BorrowedAtUtc) < end);
        }

        var total = await query.CountAsync(cancellationToken);
        var rows = await query.OrderByDescending(detail => returnedOnly ? detail.ReturnedAtUtc : detail.Borrowing.BorrowedAtUtc)
            .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(cancellationToken);
        ViewBag.From = from?.ToString("yyyy-MM-dd");
        ViewBag.To = to?.ToString("yyyy-MM-dd");
        var model = new PageViewModel<CirculationReportRow>
        {
            Items = rows.Select(detail => new CirculationReportRow(detail.BorrowingId, detail.Borrowing.Member.FullName,
                detail.BookCopy.Book.Title, detail.BookCopy.CopyCode, detail.Borrowing.BorrowedAtUtc,
                detail.Borrowing.DueAtUtc, detail.ReturnedAtUtc)).ToList(),
            Page = page,
            PageSize = pageSize,
            TotalItems = total,
            Search = from?.ToString("yyyy-MM-dd")
        };
        ViewBag.PageAction = returnedOnly ? "Returns" : "Borrowings";
        return View(returnedOnly ? "Returns" : "Borrowings", model);
    }
}