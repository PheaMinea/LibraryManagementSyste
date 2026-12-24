using LibraryManagementSystem.Data;
using LibraryManagementSystem.Models;
using LibraryManagementSystem.Services;
using LibraryManagementSystem.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace LibraryManagementSystem.Controllers;

[Authorize(Roles = "Member")]
public sealed class DigitalLibraryController : Controller
{
    private const int PageSize = 12;
    private const int MaximumReadingPage = 100_000;
    private readonly ApplicationDbContext _dbContext;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly IDigitalPdfStorage _storage;

    public DigitalLibraryController(
        ApplicationDbContext dbContext,
        UserManager<ApplicationUser> userManager,
        IDigitalPdfStorage storage)
    {
        _dbContext = dbContext;
        _userManager = userManager;
        _storage = storage;
    }

    public async Task<IActionResult> Index(
        string? search,
        int? categoryId,
        int page = 1,
        CancellationToken cancellationToken = default)
    {
        var member = await GetActiveMemberAsync(cancellationToken);
        if (member is null)
        {
            return Forbid();
        }

        search = string.IsNullOrWhiteSpace(search) ? null : search.Trim()[..Math.Min(search.Trim().Length, 100)];
        var books = _dbContext.Books.AsNoTracking().AsQueryable();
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
        var totalPages = Math.Max(1, (int)Math.Ceiling(total / (double)PageSize));
        page = Math.Clamp(page, 1, totalPages);
        var records = await books
            .Include(book => book.Category)
            .Include(book => book.Authors).ThenInclude(link => link.Author)
            .OrderBy(book => book.Title)
            .Skip((page - 1) * PageSize)
            .Take(PageSize)
            .ToListAsync(cancellationToken);
        var bookIds = records.Select(book => book.Id).ToArray();
        var progressByBook = await _dbContext.MemberBookReadingProgress.AsNoTracking()
            .Where(progress => progress.MemberId == member.Id && bookIds.Contains(progress.BookId) &&
                               progress.Book.DigitalFileName != null)
            .ToDictionaryAsync(progress => progress.BookId, cancellationToken);
        var categories = await _dbContext.Categories.AsNoTracking()
            .OrderBy(category => category.Name)
            .Select(category => new PublicCatalogCategoryViewModel(category.Id, category.Name))
            .ToListAsync(cancellationToken);

        return View(new DigitalLibraryIndexViewModel
        {
            Books = records.Select(book =>
            {
                progressByBook.TryGetValue(book.Id, out var progress);
                return new DigitalBookListItemViewModel(
                    book.Id,
                    book.Title,
                    book.Isbn,
                    book.CoverImagePath,
                    book.Category.Name,
                    string.Join(", ", book.Authors.Select(link => link.Author.FullName).OrderBy(name => name)),
                    _storage.Exists(book.DigitalFileName),
                    progress?.PageNumber,
                    progress?.LastReadAtUtc);
            }).ToList(),
            Categories = categories,
            Search = search,
            CategoryId = categoryId,
            Page = page,
            PageSize = PageSize,
            TotalItems = total
        });
    }

    public async Task<IActionResult> Read(int id, CancellationToken cancellationToken)
    {
        var member = await GetActiveMemberAsync(cancellationToken);
        if (member is null)
        {
            return Forbid();
        }

        var book = await _dbContext.Books.AsNoTracking()
            .Include(item => item.Category)
            .Include(item => item.Authors).ThenInclude(link => link.Author)
            .SingleOrDefaultAsync(item => item.Id == id && item.DigitalFileName != null, cancellationToken);
        if (book is null || _storage.OpenRead(book.DigitalFileName) is not { } pdfStream)
        {
            return NotFound();
        }

        await pdfStream.DisposeAsync();
        var resumePage = await _dbContext.MemberBookReadingProgress.AsNoTracking()
            .Where(progress => progress.MemberId == member.Id && progress.BookId == book.Id)
            .Select(progress => (int?)progress.PageNumber)
            .SingleOrDefaultAsync(cancellationToken);
        return View(new DigitalReaderViewModel
        {
            BookId = book.Id,
            Title = book.Title,
            Isbn = book.Isbn,
            CategoryName = book.Category.Name,
            AuthorNames = string.Join(", ", book.Authors.Select(link => link.Author.FullName).OrderBy(name => name)),
            ResumePage = Math.Clamp(resumePage ?? 1, 1, MaximumReadingPage)
        });
    }

    public async Task<IActionResult> Document(int id, CancellationToken cancellationToken)
    {
        var member = await GetActiveMemberAsync(cancellationToken);
        if (member is null)
        {
            return Forbid();
        }

        var fileName = await _dbContext.Books.AsNoTracking()
            .Where(book => book.Id == id && book.DigitalFileName != null)
            .Select(book => book.DigitalFileName)
            .SingleOrDefaultAsync(cancellationToken);
        var stream = _storage.OpenRead(fileName);
        if (stream is null)
        {
            return NotFound();
        }

        Response.Headers["Cache-Control"] = "private, no-store, max-age=0";
        Response.Headers["X-Content-Type-Options"] = "nosniff";
        Response.Headers["Content-Disposition"] = "inline";
        return File(stream, "application/pdf", enableRangeProcessing: true);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveProgress(int bookId, int page, CancellationToken cancellationToken)
    {
        var member = await GetActiveMemberAsync(cancellationToken);
        if (member is null)
        {
            return Forbid();
        }

        if (page is < 1 or > MaximumReadingPage ||
            !await _dbContext.Books.AnyAsync(book => book.Id == bookId && book.DigitalFileName != null, cancellationToken))
        {
            return BadRequest();
        }

        var progress = await _dbContext.MemberBookReadingProgress
            .SingleOrDefaultAsync(item => item.MemberId == member.Id && item.BookId == bookId, cancellationToken);
        if (progress is null)
        {
            progress = new MemberBookReadingProgress { MemberId = member.Id, BookId = bookId };
            _dbContext.MemberBookReadingProgress.Add(progress);
        }

        progress.PageNumber = page;
        progress.LastReadAtUtc = DateTime.UtcNow;
        await _dbContext.SaveChangesAsync(cancellationToken);
        return NoContent();
    }

    private async Task<Member?> GetActiveMemberAsync(CancellationToken cancellationToken)
    {
        var userId = _userManager.GetUserId(User);
        if (string.IsNullOrEmpty(userId))
        {
            return null;
        }

        var linkedMember = await _dbContext.Members
            .SingleOrDefaultAsync(member => member.ApplicationUserId == userId, cancellationToken);
        if (linkedMember is not null)
        {
            return linkedMember.IsActive ? linkedMember : null;
        }

        var user = await _userManager.GetUserAsync(User);
        if (string.IsNullOrWhiteSpace(user?.Email))
        {
            return null;
        }

        var matchingMembers = await _dbContext.Members
            .Where(member => member.Email.ToUpper() == user.Email.ToUpper())
            .Take(2)
            .ToListAsync(cancellationToken);
        if (matchingMembers.Count != 1)
        {
            return null;
        }

        var member = matchingMembers[0];
        if (member.ApplicationUserId is not null && member.ApplicationUserId != userId)
        {
            return null;
        }

        if (member.ApplicationUserId is null)
        {
            member.ApplicationUserId = userId;
            try
            {
                await _dbContext.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateException)
            {
                return null;
            }
        }

        return member.IsActive ? member : null;
    }
}