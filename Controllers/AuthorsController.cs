using LibraryManagementSystem.Data;
using LibraryManagementSystem.Models;
using LibraryManagementSystem.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace LibraryManagementSystem.Controllers;

[Authorize(Roles = "Admin,Librarian,Staff")]
public class AuthorsController : Controller
{
    private readonly ApplicationDbContext _dbContext;

    public AuthorsController(ApplicationDbContext dbContext) => _dbContext = dbContext;

    public async Task<IActionResult> Index(string? search, int page = 1, CancellationToken cancellationToken = default)
    {
        const int pageSize = 20;
        page = Math.Max(1, page);
        var authors = _dbContext.Authors.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            authors = authors.Where(author => author.FullName.Contains(term));
        }

        var total = await authors.CountAsync(cancellationToken);
        var rows = await authors.OrderBy(author => author.FullName).Skip((page - 1) * pageSize).Take(pageSize)
            .Select(author => new AuthorListItemViewModel
            {
                Id = author.Id,
                FullName = author.FullName,
                Biography = author.Biography,
                BookCount = author.Books.Count
            }).ToListAsync(cancellationToken);
        return View(new PageViewModel<AuthorListItemViewModel>
        {
            Items = rows,
            Page = page,
            PageSize = pageSize,
            TotalItems = total,
            Search = search
        });
    }

    public async Task<IActionResult> Details(int id, CancellationToken cancellationToken)
    {
        var author = await _dbContext.Authors.AsNoTracking().Include(item => item.Books).ThenInclude(link => link.Book)
            .SingleOrDefaultAsync(item => item.Id == id, cancellationToken);
        return author is null
            ? NotFound()
            : View(new AuthorDetailsViewModel
            {
                Id = author.Id,
                FullName = author.FullName,
                Biography = author.Biography,
                Books = author.Books.Select(link => (link.Book.Id, link.Book.Title, link.Book.Isbn)).ToList()
            });
    }

    [HttpGet]
    public IActionResult Create() => View(new AuthorFormViewModel());

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(AuthorFormViewModel model, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        _dbContext.Authors.Add(new Author { FullName = model.FullName.Trim(), Biography = model.Biography?.Trim() });
        await _dbContext.SaveChangesAsync(cancellationToken);
        TempData["Success"] = "Author created.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id, CancellationToken cancellationToken)
    {
        var author = await _dbContext.Authors.AsNoTracking().SingleOrDefaultAsync(item => item.Id == id, cancellationToken);
        return author is null
            ? NotFound()
            : View(new AuthorFormViewModel { Id = author.Id, FullName = author.FullName, Biography = author.Biography });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, AuthorFormViewModel model, CancellationToken cancellationToken)
    {
        if (id != model.Id)
        {
            return BadRequest();
        }

        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var author = await _dbContext.Authors.SingleOrDefaultAsync(item => item.Id == id, cancellationToken);
        if (author is null)
        {
            return NotFound();
        }

        author.FullName = model.FullName.Trim();
        author.Biography = model.Biography?.Trim();
        await _dbContext.SaveChangesAsync(cancellationToken);
        TempData["Success"] = "Author updated.";
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpGet]
    [Authorize(Roles = "Admin,Librarian")]
    public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
    {
        var author = await _dbContext.Authors.AsNoTracking().SingleOrDefaultAsync(item => item.Id == id, cancellationToken);
        return author is null ? NotFound() : View(author);
    }

    [HttpPost, ActionName("Delete")]
    [Authorize(Roles = "Admin,Librarian")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(int id, CancellationToken cancellationToken)
    {
        var author = await _dbContext.Authors.SingleOrDefaultAsync(item => item.Id == id, cancellationToken);
        if (author is null)
        {
            return NotFound();
        }

        if (await _dbContext.BookAuthors.AnyAsync(link => link.AuthorId == id, cancellationToken))
        {
            TempData["Error"] = "Authors assigned to books cannot be deleted.";
            return RedirectToAction(nameof(Details), new { id });
        }

        _dbContext.Authors.Remove(author);
        await _dbContext.SaveChangesAsync(cancellationToken);
        TempData["Success"] = "Author deleted.";
        return RedirectToAction(nameof(Index));
    }
}