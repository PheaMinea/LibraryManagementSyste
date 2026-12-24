using LibraryManagementSystem.Data;
using LibraryManagementSystem.Models;
using LibraryManagementSystem.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace LibraryManagementSystem.Controllers;

[Authorize(Roles = "Admin,Librarian,Staff")]
public class CategoriesController : Controller
{
    private readonly ApplicationDbContext _dbContext;

    public CategoriesController(ApplicationDbContext dbContext) => _dbContext = dbContext;

    public async Task<IActionResult> Index(string? search, int page = 1, CancellationToken cancellationToken = default)
    {
        const int pageSize = 20;
        page = Math.Max(1, page);
        var categories = _dbContext.Categories.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            categories = categories.Where(category => category.Name.Contains(term));
        }

        var total = await categories.CountAsync(cancellationToken);
        var rows = await categories.OrderBy(category => category.Name).Skip((page - 1) * pageSize).Take(pageSize)
            .Select(category => new CategoryListItemViewModel
            {
                Id = category.Id,
                Name = category.Name,
                Description = category.Description,
                BookCount = category.Books.Count
            }).ToListAsync(cancellationToken);
        return View(new PageViewModel<CategoryListItemViewModel>
        {
            Items = rows,
            Page = page,
            PageSize = pageSize,
            TotalItems = total,
            Search = search
        });
    }

    [HttpGet]
    public IActionResult Create() => View(new CategoryFormViewModel());

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(CategoryFormViewModel model, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        _dbContext.Categories.Add(new Category { Name = model.Name.Trim(), Description = model.Description?.Trim() });
        await _dbContext.SaveChangesAsync(cancellationToken);
        TempData["Success"] = "Category created.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id, CancellationToken cancellationToken)
    {
        var category = await _dbContext.Categories.AsNoTracking().SingleOrDefaultAsync(item => item.Id == id, cancellationToken);
        return category is null
            ? NotFound()
            : View(new CategoryFormViewModel { Id = category.Id, Name = category.Name, Description = category.Description });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, CategoryFormViewModel model, CancellationToken cancellationToken)
    {
        if (id != model.Id)
        {
            return BadRequest();
        }

        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var category = await _dbContext.Categories.SingleOrDefaultAsync(item => item.Id == id, cancellationToken);
        if (category is null)
        {
            return NotFound();
        }

        category.Name = model.Name.Trim();
        category.Description = model.Description?.Trim();
        await _dbContext.SaveChangesAsync(cancellationToken);
        TempData["Success"] = "Category updated.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    [Authorize(Roles = "Admin,Librarian")]
    public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
    {
        var category = await _dbContext.Categories.AsNoTracking().SingleOrDefaultAsync(item => item.Id == id, cancellationToken);
        return category is null ? NotFound() : View(category);
    }

    [HttpPost, ActionName("Delete")]
    [Authorize(Roles = "Admin,Librarian")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(int id, CancellationToken cancellationToken)
    {
        var category = await _dbContext.Categories.SingleOrDefaultAsync(item => item.Id == id, cancellationToken);
        if (category is null)
        {
            return NotFound();
        }

        if (await _dbContext.Books.AnyAsync(book => book.CategoryId == id, cancellationToken))
        {
            TempData["Error"] = "Categories assigned to books cannot be deleted.";
            return RedirectToAction(nameof(Index));
        }

        _dbContext.Categories.Remove(category);
        await _dbContext.SaveChangesAsync(cancellationToken);
        TempData["Success"] = "Category deleted.";
        return RedirectToAction(nameof(Index));
    }
}