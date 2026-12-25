using LibraryManagementSystem.Data;
using LibraryManagementSystem.Models;
using LibraryManagementSystem.Services;
using LibraryManagementSystem.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace LibraryManagementSystem.Controllers;

[AllowAnonymous]
public class CatalogController : Controller
{
    private readonly ApplicationDbContext _dbContext;
    private readonly IDigitalPdfStorage _digitalPdfStorage;

    public CatalogController(ApplicationDbContext dbContext, IDigitalPdfStorage digitalPdfStorage)
    {
        _dbContext = dbContext;
        _digitalPdfStorage = digitalPdfStorage;
    }

    public async Task<IActionResult> Index(string? search, int? categoryId, int page = 1, CancellationToken cancellationToken = default)
    {
        const int pageSize = 12;
        search = string.IsNullOrWhiteSpace(search) ? null : search.Trim()[..Math.Min(search.Trim().Length, 100)];

        var books = _dbContext.Books.AsNoTracking()
            .Include(book => book.Category)
            .Include(book => book.Authors).ThenInclude(link => link.Author)
            .AsQueryable();
        if (categoryId.HasValue)
        {
            books = books.Where(book => book.CategoryId == categoryId.Value);
        }

        if (search is not null)
        {
            books = books.Where(book => book.Title.Contains(search) || book.Isbn.Contains(search) ||
                                         book.Category.Name.Contains(search) ||
                                         book.Authors.Any(link => link.Author.FullName.Contains(search)));
        }

        var total = await books.CountAsync(cancellationToken);
        var totalPages = Math.Max(1, (int)Math.Ceiling(total / (double)pageSize));
        page = Math.Clamp(page, 1, totalPages);
        var records = await books.OrderBy(book => book.Title)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);
        var bookIds = records.Select(book => book.Id).ToArray();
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
        var categories = await _dbContext.Categories.AsNoTracking()
            .OrderBy(category => category.Name)
            .Select(category => new PublicCatalogCategoryViewModel(category.Id, category.Name))
            .ToListAsync(cancellationToken);

        return View(new PublicCatalogIndexViewModel
        {
            Books = records.Select(book => new PublicCatalogBookViewModel(
                book.Id,
                book.Isbn,
                book.Title,
                book.CoverImagePath,
                book.Category.Name,
                string.Join(", ", book.Authors.Select(link => link.Author.FullName).OrderBy(name => name)),
                book.PublicationYear,
                copyCounts.GetValueOrDefault(book.Id)?.Available ?? 0,
                copyCounts.GetValueOrDefault(book.Id)?.Total ?? 0,
                _digitalPdfStorage.Exists(book.DigitalFileName))).ToList(),
            Categories = categories,
            Search = search,
            CategoryId = categoryId,
            Page = page,
            PageSize = pageSize,
            TotalItems = total
        });
    }

    public async Task<IActionResult> Details(int id, CancellationToken cancellationToken)
    {
        var book = await _dbContext.Books.AsNoTracking()
            .Include(item => item.Category)
            .Include(item => item.Authors).ThenInclude(link => link.Author)
            .SingleOrDefaultAsync(item => item.Id == id, cancellationToken);
        if (book is null)
        {
            return NotFound();
        }

        var copyCounts = await _dbContext.BookCopies.AsNoTracking()
            .Where(copy => copy.BookId == book.Id)
            .GroupBy(copy => copy.BookId)
            .Select(group => new
            {
                Total = group.Count(),
                Available = group.Count(copy => copy.Status == CopyStatus.Available)
            })
            .SingleOrDefaultAsync(cancellationToken);

        return View(new PublicBookDetailsViewModel
        {
            Id = book.Id,
            Isbn = book.Isbn,
            Title = book.Title,
            Description = book.Description,
            Publisher = book.Publisher,
            PublicationYear = book.PublicationYear,
            CoverImagePath = book.CoverImagePath,
            CategoryName = book.Category.Name,
            HasDigitalEdition = _digitalPdfStorage.Exists(book.DigitalFileName),
            Authors = book.Authors.Select(link => link.Author.FullName).OrderBy(name => name).ToArray(),
            AvailableCopies = copyCounts?.Available ?? 0,
            TotalCopies = copyCounts?.Total ?? 0
        });
    }
}
