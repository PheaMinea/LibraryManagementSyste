using System.Diagnostics;
using LibraryManagementSystem.Data;
using LibraryManagementSystem.Models;
using LibraryManagementSystem.ViewModels;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace LibraryManagementSystem.Controllers;

public class HomeController : Controller
{
    private readonly ApplicationDbContext _dbContext;

    public HomeController(ApplicationDbContext dbContext) => _dbContext = dbContext;

    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        if (User.Identity?.IsAuthenticated == true)
        {
            if (User.IsInRole("Member"))
            {
                return RedirectToAction("Index", "MemberPortal");
            }

            return User.IsInRole("Admin") || User.IsInRole("Librarian") || User.IsInRole("Staff")
                ? RedirectToAction("Index", "Dashboard")
                : RedirectToAction("AccessDenied", "Account");
        }

        var categoryRecords = await _dbContext.Categories
            .AsNoTracking()
            .OrderByDescending(category => category.Books.Count)
            .ThenBy(category => category.Name)
            .Take(6)
            .Select(category => new
            {
                category.Id,
                category.Name,
                category.Description,
                BookCount = category.Books.Count
            })
            .ToListAsync(cancellationToken);

        var books = await _dbContext.Books
            .AsNoTracking()
            .Include(book => book.Category)
            .Include(book => book.Authors)
            .ThenInclude(bookAuthor => bookAuthor.Author)
            .OrderByDescending(book => book.CreatedAtUtc)
            .ThenBy(book => book.Title)
            .Take(4)
            .ToListAsync(cancellationToken);

        var viewModel = new PublicHomeViewModel
        {
            Categories = categoryRecords
                .Select((category, index) => new PublicHomeCategoryViewModel(
                    category.Id,
                    category.Name,
                    category.Description,
                    category.BookCount,
                    GetCategoryIcon(category.Name, index)))
                .ToList(),
            FeaturedBooks = books
                .Select(book => new PublicFeaturedBookViewModel(
                    book.Id,
                    book.Title,
                    book.CoverImagePath,
                    book.Category.Name,
                    string.Join(", ", book.Authors.Select(bookAuthor => bookAuthor.Author.FullName)),
                    book.PublicationYear))
                .ToList()
        };

        return View(viewModel);
    }

    private static string GetCategoryIcon(string name, int index)
    {
        var normalizedName = name.ToLowerInvariant();
        if (normalizedName.Contains("science")) return "bi bi-rocket-takeoff";
        if (normalizedName.Contains("history")) return "bi bi-hourglass-split";
        if (normalizedName.Contains("child")) return "bi bi-stars";
        if (normalizedName.Contains("fiction")) return "bi bi-moon-stars";
        if (normalizedName.Contains("art")) return "bi bi-palette";
        if (normalizedName.Contains("business")) return "bi bi-graph-up-arrow";

        return (index % 3) switch
        {
            0 => "bi bi-journal-bookmark",
            1 => "bi bi-lightbulb",
            _ => "bi bi-book-half"
        };
    }

    public IActionResult Privacy()
    {
        return View();
    }

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error()
    {
        return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
    }
}