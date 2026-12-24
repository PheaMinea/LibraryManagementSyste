using LibraryManagementSystem.Data;
using LibraryManagementSystem.DTOs;
using LibraryManagementSystem.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace LibraryManagementSystem.ApiControllers;

[ApiController]
[Route("api/reports")]
[Authorize(Roles = "Admin,Librarian")]
public class ReportsApiController : ControllerBase
{
    private readonly ApplicationDbContext _dbContext;

    public ReportsApiController(ApplicationDbContext dbContext) => _dbContext = dbContext;

    [HttpGet("overdue")]
    public async Task<ActionResult<PagedApiResponse<OverdueReportDto>>> Overdue(
        [FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken cancellationToken = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);
        var now = DateTime.UtcNow;
        var query = _dbContext.BorrowingDetails.AsNoTracking()
            .Include(detail => detail.Borrowing).ThenInclude(borrowing => borrowing.Member)
            .Include(detail => detail.BookCopy).ThenInclude(copy => copy.Book)
            .Where(detail => detail.ReturnedAtUtc == null && detail.Borrowing.DueAtUtc < now);
        var total = await query.CountAsync(cancellationToken);
        var rows = await query.OrderBy(detail => detail.Borrowing.DueAtUtc)
            .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(cancellationToken);
        var data = rows.Select(detail => new OverdueReportDto(
            detail.Id, detail.Borrowing.Member.FullName, detail.BookCopy.Book.Title, detail.BookCopy.CopyCode,
            detail.Borrowing.DueAtUtc, Math.Max(0, (now.Date - detail.Borrowing.DueAtUtc.Date).Days))).ToList();
        return Paged(data, page, pageSize, total);
    }

    [HttpGet("popular-books")]
    public async Task<ActionResult<PagedApiResponse<PopularBookReportDto>>> PopularBooks(
        [FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken cancellationToken = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);
        var groups = _dbContext.BorrowingDetails.AsNoTracking()
            .GroupBy(detail => new { detail.BookCopy.BookId, detail.BookCopy.Book.Title, detail.BookCopy.Book.Isbn });
        var total = await groups.CountAsync(cancellationToken);
        var rows = await groups.OrderByDescending(group => group.Count()).ThenBy(group => group.Key.Title)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .Select(group => new { group.Key.BookId, group.Key.Title, group.Key.Isbn, Count = group.Count() })
            .ToListAsync(cancellationToken);
        return Paged(rows.Select(row => new PopularBookReportDto(row.BookId, row.Title, row.Isbn, row.Count)).ToList(), page, pageSize, total);
    }

    [HttpGet("available-books")]
    public async Task<ActionResult<PagedApiResponse<AvailableBookReportDto>>> AvailableBooks(
        [FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken cancellationToken = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);
        var groups = _dbContext.BookCopies.AsNoTracking().Where(copy => copy.Status == CopyStatus.Available)
            .GroupBy(copy => new { copy.BookId, copy.Book.Title, copy.Book.Isbn, CategoryName = copy.Book.Category.Name });
        var total = await groups.CountAsync(cancellationToken);
        var rows = await groups.OrderBy(group => group.Key.Title).Skip((page - 1) * pageSize).Take(pageSize)
            .Select(group => new { group.Key.BookId, group.Key.Title, group.Key.Isbn, group.Key.CategoryName, Count = group.Count() })
            .ToListAsync(cancellationToken);
        return Paged(rows.Select(row => new AvailableBookReportDto(row.BookId, row.Title, row.Isbn, row.CategoryName, row.Count)).ToList(), page, pageSize, total);
    }

    [HttpGet("fines")]
    public async Task<ActionResult<PagedApiResponse<FineReportDto>>> Fines(
        [FromQuery] bool unpaid = false, [FromQuery] int page = 1, [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);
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
        var data = rows.Select(fine => new FineReportDto(
            fine.Id, fine.BorrowingDetail.Borrowing.Member.FullName, fine.BorrowingDetail.BookCopy.Book.Title,
            fine.BorrowingDetail.BookCopy.CopyCode, fine.Amount, fine.AmountPaid, fine.Amount - fine.AmountPaid, fine.AssessedAtUtc)).ToList();
        return Paged(data, page, pageSize, total);
    }

    [HttpGet("borrowings")]
    public Task<ActionResult<PagedApiResponse<CirculationReportDto>>> Borrowings(
        [FromQuery] DateTime? from, [FromQuery] DateTime? to, [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20, CancellationToken cancellationToken = default) => Circulation(from, to, false, page, pageSize, cancellationToken);

    [HttpGet("returns")]
    public Task<ActionResult<PagedApiResponse<CirculationReportDto>>> Returns(
        [FromQuery] DateTime? from, [FromQuery] DateTime? to, [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20, CancellationToken cancellationToken = default) => Circulation(from, to, true, page, pageSize, cancellationToken);

    [HttpGet("payments")]
    public async Task<ActionResult<PagedApiResponse<PaymentReportDto>>> Payments(
        [FromQuery] DateTime? from, [FromQuery] DateTime? to, [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20, CancellationToken cancellationToken = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);
        var query = _dbContext.FinePayments.AsNoTracking()
            .Include(payment => payment.Fine).ThenInclude(fine => fine.BorrowingDetail).ThenInclude(detail => detail.Borrowing).ThenInclude(borrowing => borrowing.Member)
            .Include(payment => payment.Fine).ThenInclude(fine => fine.BorrowingDetail).ThenInclude(detail => detail.BookCopy).ThenInclude(copy => copy.Book)
            .AsQueryable();
        if (from.HasValue)
        {
            query = query.Where(payment => payment.PaidAtUtc >= from.Value);
        }

        if (to.HasValue)
        {
            query = query.Where(payment => payment.PaidAtUtc < to.Value.AddDays(1));
        }

        var total = await query.CountAsync(cancellationToken);
        var rows = await query.OrderByDescending(payment => payment.PaidAtUtc).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(cancellationToken);
        var data = rows.Select(payment => new PaymentReportDto(
            payment.Id,
            payment.Fine.BorrowingDetail.Borrowing.Member.FullName,
            payment.Fine.BorrowingDetail.BookCopy.Book.Title,
            payment.Amount,
            payment.PaidAtUtc,
            payment.Reference)).ToList();
        return Paged(data, page, pageSize, total);
    }

    [HttpGet("members")]
    public async Task<ActionResult<PagedApiResponse<MemberReportDto>>> Members(
        [FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken cancellationToken = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);
        var total = await _dbContext.Members.CountAsync(cancellationToken);
        var rows = await _dbContext.Members.AsNoTracking().OrderBy(member => member.FullName)
            .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(cancellationToken);
        var data = new List<MemberReportDto>(rows.Count);
        foreach (var member in rows)
        {
            var currentLoans = await _dbContext.BorrowingDetails.CountAsync(detail => detail.Borrowing.MemberId == member.Id && detail.ReturnedAtUtc == null, cancellationToken);
            var balance = await _dbContext.Fines.Where(fine => fine.BorrowingDetail.Borrowing.MemberId == member.Id)
                .SumAsync(fine => (decimal?)(fine.Amount - fine.AmountPaid), cancellationToken) ?? 0m;
            data.Add(new MemberReportDto(member.Id, member.MemberNumber, member.FullName, member.IsActive, currentLoans, balance));
        }

        return Paged(data, page, pageSize, total);
    }

    private async Task<ActionResult<PagedApiResponse<CirculationReportDto>>> Circulation(
        DateTime? from, DateTime? to, bool returnedOnly, int page, int pageSize, CancellationToken cancellationToken)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);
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
        var data = rows.Select(detail => new CirculationReportDto(
            detail.BorrowingId, detail.Borrowing.Member.FullName, detail.BookCopy.Book.Title, detail.BookCopy.CopyCode,
            detail.Borrowing.BorrowedAtUtc, detail.Borrowing.DueAtUtc, detail.ReturnedAtUtc)).ToList();
        return Paged(data, page, pageSize, total);
    }

    private static ActionResult<PagedApiResponse<T>> Paged<T>(IReadOnlyList<T> data, int page, int pageSize, int total) =>
        new(new PagedApiResponse<T>(true, data, new PageMetadata(page, pageSize, total, (int)Math.Ceiling(total / (double)pageSize))));
}