using System.Security.Claims;
using LibraryManagementSystem.Data;
using LibraryManagementSystem.DTOs;
using LibraryManagementSystem.Models;
using LibraryManagementSystem.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace LibraryManagementSystem.ApiControllers;

[ApiController]
[Route("api/fines")]
[Authorize(Roles = "Admin,Librarian,Staff")]
public class FinesApiController : ControllerBase
{
    private readonly ApplicationDbContext _dbContext;
    private readonly IBorrowingService _borrowingService;

    public FinesApiController(ApplicationDbContext dbContext, IBorrowingService borrowingService)
    {
        _dbContext = dbContext;
        _borrowingService = borrowingService;
    }

    [HttpGet]
    public async Task<ActionResult<PagedApiResponse<FineDto>>> GetAll(
        [FromQuery] bool? unpaid, [FromQuery] int? memberId, [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20, CancellationToken cancellationToken = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);
        var fines = _dbContext.Fines.AsNoTracking()
            .Include(fine => fine.BorrowingDetail).ThenInclude(detail => detail.Borrowing).ThenInclude(borrowing => borrowing.Member)
            .Include(fine => fine.BorrowingDetail).ThenInclude(detail => detail.BookCopy).ThenInclude(copy => copy.Book)
            .Include(fine => fine.Payments)
            .AsQueryable();
        if (unpaid == true)
        {
            fines = fines.Where(fine => fine.AmountPaid < fine.Amount);
        }

        if (memberId.HasValue)
        {
            fines = fines.Where(fine => fine.BorrowingDetail.Borrowing.MemberId == memberId.Value);
        }

        var total = await fines.CountAsync(cancellationToken);
        var rows = await fines.OrderByDescending(fine => fine.AssessedAtUtc).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(cancellationToken);
        return Ok(new PagedApiResponse<FineDto>(true, rows.Select(ToDto).ToList(),
            new PageMetadata(page, pageSize, total, (int)Math.Ceiling(total / (double)pageSize))));
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<ApiResponse<FineDto>>> GetById(int id, CancellationToken cancellationToken)
    {
        var fine = await LoadAsync(id, cancellationToken);
        return fine is null
            ? NotFound(new ApiResponse<FineDto>(false, null, "Fine not found."))
            : Ok(new ApiResponse<FineDto>(true, ToDto(fine)));
    }

    [HttpPost("{id:int}/payments")]
    public async Task<ActionResult<ApiResponse<FineDto>>> RecordPayment(int id, FinePaymentRequestDto input, CancellationToken cancellationToken)
    {
        try
        {
            await _borrowingService.RecordFinePaymentAsync(id, input.Amount, input.Reference,
                User.FindFirstValue(ClaimTypes.NameIdentifier), cancellationToken);
            var fine = await LoadAsync(id, cancellationToken);
            return Ok(new ApiResponse<FineDto>(true, ToDto(fine!)));
        }
        catch (InvalidOperationException exception)
        {
            return Conflict(new ApiResponse<object>(false, null, exception.Message));
        }
    }

    private Task<Fine?> LoadAsync(int id, CancellationToken cancellationToken) => _dbContext.Fines.AsNoTracking()
        .Include(fine => fine.BorrowingDetail).ThenInclude(detail => detail.Borrowing).ThenInclude(borrowing => borrowing.Member)
        .Include(fine => fine.BorrowingDetail).ThenInclude(detail => detail.BookCopy).ThenInclude(copy => copy.Book)
        .Include(fine => fine.Payments)
        .SingleOrDefaultAsync(fine => fine.Id == id, cancellationToken);

    private static FineDto ToDto(Fine fine) => new(
        fine.Id,
        fine.BorrowingDetailId,
        fine.BorrowingDetail.Borrowing.Member.FullName,
        fine.BorrowingDetail.BookCopy.Book.Title,
        fine.BorrowingDetail.BookCopy.CopyCode,
        fine.Amount,
        fine.AmountPaid,
        fine.Amount - fine.AmountPaid,
        fine.AssessedAtUtc,
        fine.Notes,
        fine.Payments.OrderBy(payment => payment.PaidAtUtc)
            .Select(payment => new FinePaymentDto(payment.Id, payment.Amount, payment.PaidAtUtc, payment.Reference)).ToList());
}