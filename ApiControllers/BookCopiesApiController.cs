using LibraryManagementSystem.Data;
using LibraryManagementSystem.DTOs;
using LibraryManagementSystem.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace LibraryManagementSystem.ApiControllers;

[ApiController]
[Route("api/book-copies")]
[Authorize(Roles = "Admin,Librarian,Staff")]
public class BookCopiesApiController : ControllerBase
{
    private readonly ApplicationDbContext _dbContext;

    public BookCopiesApiController(ApplicationDbContext dbContext) => _dbContext = dbContext;

    [HttpGet]
    public async Task<ActionResult<PagedApiResponse<BookCopyDto>>> GetAll(
        [FromQuery] int? bookId, [FromQuery] CopyStatus? status, [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20, CancellationToken cancellationToken = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);
        var copies = _dbContext.BookCopies.AsNoTracking().Include(copy => copy.Book).AsQueryable();
        if (bookId.HasValue)
        {
            copies = copies.Where(copy => copy.BookId == bookId.Value);
        }

        if (status.HasValue)
        {
            copies = copies.Where(copy => copy.Status == status.Value);
        }

        var total = await copies.CountAsync(cancellationToken);
        var data = await copies.OrderBy(copy => copy.Book.Title).ThenBy(copy => copy.CopyCode)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .Select(copy => new BookCopyDto(copy.Id, copy.BookId, copy.Book.Title, copy.CopyCode, copy.Status.ToString()))
            .ToListAsync(cancellationToken);
        return Ok(new PagedApiResponse<BookCopyDto>(true, data,
            new PageMetadata(page, pageSize, total, (int)Math.Ceiling(total / (double)pageSize))));
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<ApiResponse<BookCopyDto>>> GetById(int id, CancellationToken cancellationToken)
    {
        var copy = await _dbContext.BookCopies.AsNoTracking().Where(item => item.Id == id)
            .Select(item => new BookCopyDto(item.Id, item.BookId, item.Book.Title, item.CopyCode, item.Status.ToString()))
            .SingleOrDefaultAsync(cancellationToken);
        return copy is null
            ? NotFound(new ApiResponse<BookCopyDto>(false, null, "Book copy not found."))
            : Ok(new ApiResponse<BookCopyDto>(true, copy));
    }

    [HttpPost]
    public async Task<ActionResult<ApiResponse<BookCopyDto>>> Create(BookCopyInputDto input, CancellationToken cancellationToken)
    {
        if (!await _dbContext.Books.AnyAsync(book => book.Id == input.BookId, cancellationToken))
        {
            return BadRequest(new ApiResponse<BookCopyDto>(false, null, "The selected book does not exist."));
        }

        if (await _dbContext.BookCopies.AnyAsync(copy => copy.CopyCode == input.CopyCode.Trim(), cancellationToken))
        {
            return Conflict(new ApiResponse<BookCopyDto>(false, null, "A copy with this code already exists."));
        }

        var copy = new BookCopy { BookId = input.BookId, CopyCode = input.CopyCode.Trim() };
        _dbContext.BookCopies.Add(copy);
        await _dbContext.SaveChangesAsync(cancellationToken);
        var dto = await LoadDtoAsync(copy.Id, cancellationToken);
        return CreatedAtAction(nameof(GetById), new { id = copy.Id }, new ApiResponse<BookCopyDto>(true, dto));
    }

    [HttpPut("{id:int}")]
    public async Task<ActionResult<ApiResponse<BookCopyDto>>> Update(int id, BookCopyInputDto input, CancellationToken cancellationToken)
    {
        var copy = await _dbContext.BookCopies.SingleOrDefaultAsync(item => item.Id == id, cancellationToken);
        if (copy is null)
        {
            return NotFound(new ApiResponse<BookCopyDto>(false, null, "Book copy not found."));
        }

        if (copy.BookId != input.BookId || copy.Status != CopyStatus.Available ||
            await _dbContext.BorrowingDetails.AnyAsync(detail => detail.BookCopyId == id, cancellationToken))
        {
            return Conflict(new ApiResponse<BookCopyDto>(false, null, "A copy can only be renamed while available and without borrowing history; its book assignment is immutable."));
        }

        if (await _dbContext.BookCopies.AnyAsync(item => item.Id != id && item.CopyCode == input.CopyCode.Trim(), cancellationToken))
        {
            return Conflict(new ApiResponse<BookCopyDto>(false, null, "A copy with this code already exists."));
        }

        copy.CopyCode = input.CopyCode.Trim();
        await _dbContext.SaveChangesAsync(cancellationToken);
        return Ok(new ApiResponse<BookCopyDto>(true, await LoadDtoAsync(id, cancellationToken)));
    }

    [HttpDelete("{id:int}")]
    [Authorize(Roles = "Admin,Librarian")]
    public async Task<IActionResult> Withdraw(int id, CancellationToken cancellationToken)
    {
        var copy = await _dbContext.BookCopies.SingleOrDefaultAsync(item => item.Id == id, cancellationToken);
        if (copy is null)
        {
            return NotFound(new ApiResponse<object>(false, null, "Book copy not found."));
        }

        if (copy.Status is CopyStatus.Borrowed or CopyStatus.Reserved)
        {
            return Conflict(new ApiResponse<object>(false, null, "A checked-out or reserved copy cannot be withdrawn."));
        }

        copy.Status = CopyStatus.Withdrawn;
        await _dbContext.SaveChangesAsync(cancellationToken);
        return NoContent();
    }

    private Task<BookCopyDto?> LoadDtoAsync(int id, CancellationToken cancellationToken) => _dbContext.BookCopies.AsNoTracking()
        .Where(copy => copy.Id == id)
        .Select(copy => new BookCopyDto(copy.Id, copy.BookId, copy.Book.Title, copy.CopyCode, copy.Status.ToString()))
        .SingleOrDefaultAsync(cancellationToken);
}