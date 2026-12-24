using LibraryManagementSystem.Data;
using LibraryManagementSystem.DTOs;
using LibraryManagementSystem.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace LibraryManagementSystem.ApiControllers;

[ApiController]
[Route("api/categories")]
[Authorize(Roles = "Admin,Librarian,Staff")]
public class CategoriesApiController : ControllerBase
{
    private readonly ApplicationDbContext _dbContext;

    public CategoriesApiController(ApplicationDbContext dbContext) => _dbContext = dbContext;

    [HttpGet]
    public async Task<ActionResult<PagedApiResponse<CategoryDto>>> GetAll(
        [FromQuery] string? search, [FromQuery] int page = 1, [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);
        var categories = _dbContext.Categories.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            categories = categories.Where(category => category.Name.Contains(term));
        }

        var total = await categories.CountAsync(cancellationToken);
        var data = await categories.OrderBy(category => category.Name).Skip((page - 1) * pageSize).Take(pageSize)
            .Select(category => new CategoryDto(category.Id, category.Name, category.Description, category.Books.Count))
            .ToListAsync(cancellationToken);
        return Ok(new PagedApiResponse<CategoryDto>(true, data,
            new PageMetadata(page, pageSize, total, (int)Math.Ceiling(total / (double)pageSize))));
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<ApiResponse<CategoryDto>>> GetById(int id, CancellationToken cancellationToken)
    {
        var category = await _dbContext.Categories.AsNoTracking().Where(item => item.Id == id)
            .Select(item => new CategoryDto(item.Id, item.Name, item.Description, item.Books.Count))
            .SingleOrDefaultAsync(cancellationToken);
        return category is null
            ? NotFound(new ApiResponse<CategoryDto>(false, null, "Category not found."))
            : Ok(new ApiResponse<CategoryDto>(true, category));
    }

    [HttpPost]
    public async Task<ActionResult<ApiResponse<CategoryDto>>> Create(CategoryInputDto input, CancellationToken cancellationToken)
    {
        var category = new Category { Name = input.Name.Trim(), Description = input.Description?.Trim() };
        _dbContext.Categories.Add(category);
        await _dbContext.SaveChangesAsync(cancellationToken);
        return CreatedAtAction(nameof(GetById), new { id = category.Id },
            new ApiResponse<CategoryDto>(true, new CategoryDto(category.Id, category.Name, category.Description, 0)));
    }

    [HttpPut("{id:int}")]
    public async Task<ActionResult<ApiResponse<CategoryDto>>> Update(int id, CategoryInputDto input, CancellationToken cancellationToken)
    {
        var category = await _dbContext.Categories.SingleOrDefaultAsync(item => item.Id == id, cancellationToken);
        if (category is null)
        {
            return NotFound(new ApiResponse<CategoryDto>(false, null, "Category not found."));
        }

        category.Name = input.Name.Trim();
        category.Description = input.Description?.Trim();
        await _dbContext.SaveChangesAsync(cancellationToken);
        return Ok(new ApiResponse<CategoryDto>(true,
            new CategoryDto(category.Id, category.Name, category.Description, await _dbContext.Books.CountAsync(book => book.CategoryId == id, cancellationToken))));
    }

    [HttpDelete("{id:int}")]
    [Authorize(Roles = "Admin,Librarian")]
    public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
    {
        var category = await _dbContext.Categories.SingleOrDefaultAsync(item => item.Id == id, cancellationToken);
        if (category is null)
        {
            return NotFound(new ApiResponse<object>(false, null, "Category not found."));
        }

        if (await _dbContext.Books.AnyAsync(book => book.CategoryId == id, cancellationToken))
        {
            return Conflict(new ApiResponse<object>(false, null, "Categories containing books cannot be deleted."));
        }

        _dbContext.Categories.Remove(category);
        await _dbContext.SaveChangesAsync(cancellationToken);
        return NoContent();
    }
}