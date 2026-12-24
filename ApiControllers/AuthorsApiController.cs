using LibraryManagementSystem.Data;
using LibraryManagementSystem.DTOs;
using LibraryManagementSystem.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace LibraryManagementSystem.ApiControllers;

[ApiController]
[Route("api/authors")]
[Authorize(Roles = "Admin,Librarian,Staff")]
public class AuthorsApiController : ControllerBase
{
    private readonly ApplicationDbContext _dbContext;

    public AuthorsApiController(ApplicationDbContext dbContext) => _dbContext = dbContext;

    [HttpGet]
    public async Task<ActionResult<PagedApiResponse<AuthorDto>>> GetAll(
        [FromQuery] string? search, [FromQuery] int page = 1, [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);
        var authors = _dbContext.Authors.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            authors = authors.Where(author => author.FullName.Contains(term));
        }

        var total = await authors.CountAsync(cancellationToken);
        var data = await authors.OrderBy(author => author.FullName).Skip((page - 1) * pageSize).Take(pageSize)
            .Select(author => new AuthorDto(author.Id, author.FullName, author.Biography, author.Books.Count))
            .ToListAsync(cancellationToken);
        return Ok(new PagedApiResponse<AuthorDto>(true, data,
            new PageMetadata(page, pageSize, total, (int)Math.Ceiling(total / (double)pageSize))));
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<ApiResponse<AuthorDto>>> GetById(int id, CancellationToken cancellationToken)
    {
        var author = await _dbContext.Authors.AsNoTracking().Where(item => item.Id == id)
            .Select(item => new AuthorDto(item.Id, item.FullName, item.Biography, item.Books.Count))
            .SingleOrDefaultAsync(cancellationToken);
        return author is null
            ? NotFound(new ApiResponse<AuthorDto>(false, null, "Author not found."))
            : Ok(new ApiResponse<AuthorDto>(true, author));
    }

    [HttpPost]
    public async Task<ActionResult<ApiResponse<AuthorDto>>> Create(AuthorInputDto input, CancellationToken cancellationToken)
    {
        var author = new Author { FullName = input.FullName.Trim(), Biography = input.Biography?.Trim() };
        _dbContext.Authors.Add(author);
        await _dbContext.SaveChangesAsync(cancellationToken);
        return CreatedAtAction(nameof(GetById), new { id = author.Id },
            new ApiResponse<AuthorDto>(true, new AuthorDto(author.Id, author.FullName, author.Biography, 0)));
    }

    [HttpPut("{id:int}")]
    public async Task<ActionResult<ApiResponse<AuthorDto>>> Update(int id, AuthorInputDto input, CancellationToken cancellationToken)
    {
        var author = await _dbContext.Authors.SingleOrDefaultAsync(item => item.Id == id, cancellationToken);
        if (author is null)
        {
            return NotFound(new ApiResponse<AuthorDto>(false, null, "Author not found."));
        }

        author.FullName = input.FullName.Trim();
        author.Biography = input.Biography?.Trim();
        await _dbContext.SaveChangesAsync(cancellationToken);
        return Ok(new ApiResponse<AuthorDto>(true,
            new AuthorDto(author.Id, author.FullName, author.Biography, await _dbContext.BookAuthors.CountAsync(link => link.AuthorId == id, cancellationToken))));
    }

    [HttpDelete("{id:int}")]
    [Authorize(Roles = "Admin,Librarian")]
    public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
    {
        var author = await _dbContext.Authors.SingleOrDefaultAsync(item => item.Id == id, cancellationToken);
        if (author is null)
        {
            return NotFound(new ApiResponse<object>(false, null, "Author not found."));
        }

        if (await _dbContext.BookAuthors.AnyAsync(link => link.AuthorId == id, cancellationToken))
        {
            return Conflict(new ApiResponse<object>(false, null, "Authors assigned to books cannot be deleted."));
        }

        _dbContext.Authors.Remove(author);
        await _dbContext.SaveChangesAsync(cancellationToken);
        return NoContent();
    }
}