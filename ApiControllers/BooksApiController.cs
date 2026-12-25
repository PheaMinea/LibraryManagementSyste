using LibraryManagementSystem.Data;
using LibraryManagementSystem.DTOs;
using LibraryManagementSystem.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace LibraryManagementSystem.ApiControllers;

[ApiController]
[Route("api/books")]
[Authorize(Roles = "Admin,Librarian,Staff")]
public class BooksApiController : ControllerBase
{
    private readonly ApplicationDbContext _dbContext;

    public BooksApiController(ApplicationDbContext dbContext) => _dbContext = dbContext;

    [HttpGet]
    public async Task<ActionResult<PagedApiResponse<BookDto>>> GetAll(
        [FromQuery] string? search,
        [FromQuery] int? categoryId,
        [FromQuery] string sortBy = "title",
        [FromQuery] bool descending = false,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);
        var books = _dbContext.Books.AsNoTracking()
            .Include(book => book.Category)
            .Include(book => book.Authors).ThenInclude(link => link.Author)
            .AsQueryable();

        if (categoryId.HasValue)
        {
            books = books.Where(book => book.CategoryId == categoryId.Value);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            books = books.Where(book => book.Title.Contains(term) || book.Isbn.Contains(term) ||
                                         book.Authors.Any(link => link.Author.FullName.Contains(term)) ||
                                         book.Category.Name.Contains(term));
        }

        books = (sortBy.ToLowerInvariant(), descending) switch
        {
            ("isbn", false) => books.OrderBy(book => book.Isbn),
            ("isbn", true) => books.OrderByDescending(book => book.Isbn),
            ("year", false) => books.OrderBy(book => book.PublicationYear),
            ("year", true) => books.OrderByDescending(book => book.PublicationYear),
            (_, true) => books.OrderByDescending(book => book.Title),
            _ => books.OrderBy(book => book.Title)
        };

        var total = await books.CountAsync(cancellationToken);
        var rows = await books.Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(cancellationToken);
        var bookIds = rows.Select(book => book.Id).ToArray();
        var copyCounts = await _dbContext.BookCopies.AsNoTracking()
            .Where(copy => bookIds.Contains(copy.BookId))
            .GroupBy(copy => copy.BookId)
            .Select(group => new
            {
                BookId = group.Key,
                Total = group.Count(),
                Available = group.Count(copy => copy.Status == CopyStatus.Available)
            })
            .ToDictionaryAsync(counts => counts.BookId, cancellationToken);
        var data = rows.Select(book =>
        {
            var counts = copyCounts.GetValueOrDefault(book.Id);
            return ToDto(book, counts?.Total ?? 0, counts?.Available ?? 0);
        }).ToList();
        return Ok(new PagedApiResponse<BookDto>(true, data,
            new PageMetadata(page, pageSize, total, (int)Math.Ceiling(total / (double)pageSize))));
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<ApiResponse<BookDto>>> GetById(int id, CancellationToken cancellationToken)
    {
        var book = await LoadBookDto(id, cancellationToken);
        return book is null
            ? NotFound(new ApiResponse<BookDto>(false, null, "Book not found."))
            : Ok(new ApiResponse<BookDto>(true, book));
    }

    [HttpPost]
    public async Task<ActionResult<ApiResponse<BookDto>>> Create(BookInputDto input, CancellationToken cancellationToken)
    {
        if (await _dbContext.Books.AnyAsync(book => book.Isbn == input.Isbn, cancellationToken))
        {
            return Conflict(new ApiResponse<BookDto>(false, null, "A book with this ISBN already exists."));
        }

        if (!await _dbContext.Categories.AnyAsync(category => category.Id == input.CategoryId, cancellationToken) ||
            !await AuthorsExist(input.AuthorIds, cancellationToken))
        {
            return BadRequest(new ApiResponse<BookDto>(false, null, "Choose an existing category and existing authors."));
        }

        var book = new Book
        {
            Isbn = input.Isbn.Trim(),
            Title = input.Title.Trim(),
            Description = input.Description?.Trim(),
            Publisher = input.Publisher?.Trim(),
            PublicationYear = input.PublicationYear,
            CoverImagePath = input.CoverImagePath?.Trim(),
            CategoryId = input.CategoryId,
            Authors = input.AuthorIds.Distinct().Select(authorId => new BookAuthor { AuthorId = authorId }).ToList()
        };
        _dbContext.Books.Add(book);
        await _dbContext.SaveChangesAsync(cancellationToken);
        var created = await LoadBookDto(book.Id, cancellationToken);
        return CreatedAtAction(nameof(GetById), new { id = book.Id }, new ApiResponse<BookDto>(true, created!));
    }

    [HttpPut("{id:int}")]
    public async Task<ActionResult<ApiResponse<BookDto>>> Update(int id, BookInputDto input, CancellationToken cancellationToken)
    {
        var book = await _dbContext.Books.Include(item => item.Authors).SingleOrDefaultAsync(item => item.Id == id, cancellationToken);
        if (book is null)
        {
            return NotFound(new ApiResponse<BookDto>(false, null, "Book not found."));
        }

        if (await _dbContext.Books.AnyAsync(item => item.Id != id && item.Isbn == input.Isbn, cancellationToken))
        {
            return Conflict(new ApiResponse<BookDto>(false, null, "A book with this ISBN already exists."));
        }

        if (!await _dbContext.Categories.AnyAsync(category => category.Id == input.CategoryId, cancellationToken) ||
            !await AuthorsExist(input.AuthorIds, cancellationToken))
        {
            return BadRequest(new ApiResponse<BookDto>(false, null, "Choose an existing category and existing authors."));
        }

        book.Isbn = input.Isbn.Trim();
        book.Title = input.Title.Trim();
        book.Description = input.Description?.Trim();
        book.Publisher = input.Publisher?.Trim();
        book.PublicationYear = input.PublicationYear;
        book.CoverImagePath = input.CoverImagePath?.Trim();
        book.CategoryId = input.CategoryId;
        _dbContext.BookAuthors.RemoveRange(book.Authors);
        book.Authors = input.AuthorIds.Distinct().Select(authorId => new BookAuthor { BookId = id, AuthorId = authorId }).ToList();
        await _dbContext.BookAuthors.AddRangeAsync(book.Authors, cancellationToken);
        await _dbContext.SaveChangesAsync(cancellationToken);
        var updated = await LoadBookDto(id, cancellationToken);
        return Ok(new ApiResponse<BookDto>(true, updated!));
    }

    [HttpDelete("{id:int}")]
    [Authorize(Roles = "Admin,Librarian")]
    public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
    {
        var book = await _dbContext.Books.Include(item => item.Authors)
            .SingleOrDefaultAsync(item => item.Id == id, cancellationToken);
        if (book is null)
        {
            return NotFound(new ApiResponse<object>(false, null, "Book not found."));
        }

        if (await _dbContext.BookCopies.AnyAsync(copy => copy.BookId == id, cancellationToken) ||
            await _dbContext.Reservations.AnyAsync(item => item.BookId == id, cancellationToken))
        {
            return Conflict(new ApiResponse<object>(false, null, "Books with copies or reservation history cannot be deleted."));
        }

        _dbContext.BookAuthors.RemoveRange(book.Authors);
        _dbContext.Books.Remove(book);
        await _dbContext.SaveChangesAsync(cancellationToken);
        return NoContent();
    }

    private async Task<BookDto?> LoadBookDto(int id, CancellationToken cancellationToken)
    {
        var book = await _dbContext.Books.AsNoTracking()
            .Include(item => item.Category)
            .Include(item => item.Authors).ThenInclude(link => link.Author)
            .SingleOrDefaultAsync(item => item.Id == id, cancellationToken);
        if (book is null)
        {
            return null;
        }

        var copyCounts = await _dbContext.BookCopies.AsNoTracking()
            .Where(copy => copy.BookId == id)
            .GroupBy(copy => copy.BookId)
            .Select(group => new
            {
                Total = group.Count(),
                Available = group.Count(copy => copy.Status == CopyStatus.Available)
            })
            .SingleOrDefaultAsync(cancellationToken);

        return ToDto(book, copyCounts?.Total ?? 0, copyCounts?.Available ?? 0);
    }

    private async Task<bool> AuthorsExist(IReadOnlyCollection<int> authorIds, CancellationToken cancellationToken) =>
        authorIds.Count == 0 || await _dbContext.Authors.CountAsync(author => authorIds.Distinct().Contains(author.Id), cancellationToken) == authorIds.Distinct().Count();

    private static BookDto ToDto(Book book, int totalCopies, int availableCopies) => new(
        book.Id, book.Isbn, book.Title, book.Description, book.Publisher, book.PublicationYear, book.CoverImagePath,
        book.CategoryId, book.Category.Name, book.Authors.Select(link => link.Author.FullName).OrderBy(name => name).ToArray(),
        totalCopies, availableCopies);
}
