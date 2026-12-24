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
[Route("api/borrowings")]
[Authorize(Roles = "Admin,Librarian,Staff")]
public class BorrowingsApiController : ControllerBase
{
    private readonly ApplicationDbContext _dbContext;
    private readonly IBorrowingService _borrowingService;

    public BorrowingsApiController(ApplicationDbContext dbContext, IBorrowingService borrowingService)
    {
        _dbContext = dbContext;
        _borrowingService = borrowingService;
    }

    [HttpGet]
    public async Task<ActionResult<PagedApiResponse<BorrowingDto>>> GetAll(
        [FromQuery] string? search, [FromQuery] string? status, [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20, CancellationToken cancellationToken = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);
        var borrowings = _dbContext.Borrowings.AsNoTracking()
            .Include(item => item.Member)
            .Include(item => item.Details).ThenInclude(detail => detail.BookCopy).ThenInclude(copy => copy.Book)
            .Include(item => item.Details).ThenInclude(detail => detail.Fine)
            .AsQueryable();
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            borrowings = borrowings.Where(item => item.Member.FullName.Contains(term) || item.Member.MemberNumber.Contains(term));
        }

        if (!string.IsNullOrWhiteSpace(status))
        {
            if (!Enum.TryParse<BorrowingStatus>(status, true, out var parsedStatus) || !Enum.IsDefined(parsedStatus))
            {
                return BadRequest(new ApiResponse<object>(false, null, "Unsupported borrowing status."));
            }

            borrowings = borrowings.Where(item => item.Status == parsedStatus);
        }

        var total = await borrowings.CountAsync(cancellationToken);
        var rows = await borrowings.OrderByDescending(item => item.BorrowedAtUtc)
            .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(cancellationToken);
        var data = rows.Select(ToDto).ToList();
        return Ok(new PagedApiResponse<BorrowingDto>(true, data,
            new PageMetadata(page, pageSize, total, (int)Math.Ceiling(total / (double)pageSize))));
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<ApiResponse<BorrowingDto>>> GetById(int id, CancellationToken cancellationToken)
    {
        var borrowing = await LoadBorrowing(id, cancellationToken);
        return borrowing is null
            ? NotFound(new ApiResponse<BorrowingDto>(false, null, "Borrowing record not found."))
            : Ok(new ApiResponse<BorrowingDto>(true, ToDto(borrowing)));
    }

    [HttpPost]
    public async Task<ActionResult<ApiResponse<BorrowingDto>>> Create(BorrowingRequestDto input, CancellationToken cancellationToken)
    {
        try
        {
            var id = await _borrowingService.BorrowAsync(input.MemberId, input.BookCopyIds,
                User.FindFirstValue(ClaimTypes.NameIdentifier), cancellationToken);
            var borrowing = await LoadBorrowing(id, cancellationToken);
            return CreatedAtAction(nameof(GetById), new { id }, new ApiResponse<BorrowingDto>(true, ToDto(borrowing!)));
        }
        catch (InvalidOperationException exception)
        {
            return BadRequest(new ApiResponse<object>(false, null, exception.Message));
        }
    }

    [HttpPost("{id:int}/return")]
    public async Task<ActionResult<ApiResponse<BorrowingDto>>> Return(int id, ReturnRequestDto input, CancellationToken cancellationToken)
    {
        var selectedIds = input.BorrowingDetailIds.Distinct().ToArray();
        if (selectedIds.Length != input.BorrowingDetailIds.Count ||
            await _dbContext.BorrowingDetails.CountAsync(detail => detail.BorrowingId == id && selectedIds.Contains(detail.Id) && detail.ReturnedAtUtc == null, cancellationToken) != selectedIds.Length)
        {
            return BadRequest(new ApiResponse<object>(false, null, "Select only unreturned details belonging to this borrowing."));
        }

        if (!await _dbContext.Borrowings.AnyAsync(item => item.Id == id, cancellationToken))
        {
            return NotFound(new ApiResponse<object>(false, null, "Borrowing record not found."));
        }

        try
        {
            await _borrowingService.ReturnAsync(selectedIds, cancellationToken);
            var borrowing = await LoadBorrowing(id, cancellationToken);
            return Ok(new ApiResponse<BorrowingDto>(true, ToDto(borrowing!)));
        }
        catch (InvalidOperationException exception)
        {
            return Conflict(new ApiResponse<object>(false, null, exception.Message));
        }
    }

    private Task<Borrowing?> LoadBorrowing(int id, CancellationToken cancellationToken) => _dbContext.Borrowings.AsNoTracking()
        .Include(item => item.Member)
        .Include(item => item.Details).ThenInclude(detail => detail.BookCopy).ThenInclude(copy => copy.Book)
        .Include(item => item.Details).ThenInclude(detail => detail.Fine)
        .SingleOrDefaultAsync(item => item.Id == id, cancellationToken);

    private static BorrowingDto ToDto(Borrowing borrowing) => new(
        borrowing.Id,
        borrowing.MemberId,
        borrowing.Member.FullName,
        borrowing.BorrowedAtUtc,
        borrowing.DueAtUtc,
        borrowing.Status,
        borrowing.Details.Select(detail => new BorrowingDetailDto(
            detail.Id, detail.BookCopy.Book.Title, detail.BookCopy.CopyCode, detail.ReturnedAtUtc, detail.Fine?.Amount)).ToList());
}