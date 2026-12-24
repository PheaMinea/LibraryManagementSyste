using LibraryManagementSystem.Data;
using LibraryManagementSystem.Models;
using LibraryManagementSystem.Services;
using LibraryManagementSystem.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;

namespace LibraryManagementSystem.Controllers;

[Authorize(Roles = "Admin,Librarian,Staff")]
public class BooksController : Controller
{
    private const long MaximumCoverImageSize = 5 * 1024 * 1024;
    private const string BookCoverUploadPrefix = "/uploads/books/";

    private readonly ApplicationDbContext _dbContext;
    private readonly IWebHostEnvironment _environment;
    private readonly IStringLocalizer<SharedResource> _localizer;
    private readonly ILogger<BooksController> _logger;
    private readonly IDigitalPdfStorage _digitalPdfStorage;

    public BooksController(
        ApplicationDbContext dbContext,
        IWebHostEnvironment environment,
        IStringLocalizer<SharedResource> localizer,
        ILogger<BooksController> logger,
        IDigitalPdfStorage digitalPdfStorage)
    {
        _dbContext = dbContext;
        _environment = environment;
        _localizer = localizer;
        _logger = logger;
        _digitalPdfStorage = digitalPdfStorage;
    }

    public async Task<IActionResult> Index(string? search, int? categoryId, int page = 1, CancellationToken cancellationToken = default)
    {
        const int pageSize = 12;
        page = Math.Max(1, page);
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
                                         book.Category.Name.Contains(term) ||
                                         book.Authors.Any(link => link.Author.FullName.Contains(term)));
        }

        var total = await books.CountAsync(cancellationToken);
        var records = await books.OrderBy(book => book.Title).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(cancellationToken);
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
            .ToDictionaryAsync(item => item.BookId, cancellationToken);
        var viewModel = new PageViewModel<BookListItemViewModel>
        {
            Items = records.Select(book => new BookListItemViewModel
            {
                Id = book.Id,
                Isbn = book.Isbn,
                Title = book.Title,
                Publisher = book.Publisher,
                PublicationYear = book.PublicationYear,
                CoverImagePath = book.CoverImagePath,
                CategoryName = book.Category.Name,
                Authors = string.Join(", ", book.Authors.Select(link => link.Author.FullName)),
                TotalCopies = copyCounts.GetValueOrDefault(book.Id)?.Total ?? 0,
                AvailableCopies = copyCounts.GetValueOrDefault(book.Id)?.Available ?? 0
            }).ToList(),
            Page = page,
            PageSize = pageSize,
            TotalItems = total,
            Search = search
        };
        ViewBag.Categories = await _dbContext.Categories.AsNoTracking().OrderBy(item => item.Name)
            .Select(item => new SelectListItem(item.Name, item.Id.ToString(), item.Id == categoryId)).ToListAsync(cancellationToken);
        ViewBag.CategoryId = categoryId;
        return View(viewModel);
    }

    public async Task<IActionResult> Details(int id, CancellationToken cancellationToken)
    {
        var book = await _dbContext.Books.AsNoTracking()
            .Include(item => item.Category)
            .Include(item => item.Authors).ThenInclude(link => link.Author)
            .Include(item => item.Copies)
            .SingleOrDefaultAsync(item => item.Id == id, cancellationToken);
        if (book is null)
        {
            return NotFound();
        }

        return View(new BookDetailsViewModel
        {
            Id = book.Id,
            Isbn = book.Isbn,
            Title = book.Title,
            Description = book.Description,
            Publisher = book.Publisher,
            PublicationYear = book.PublicationYear,
            CoverImagePath = book.CoverImagePath,
            HasDigitalEdition = _digitalPdfStorage.Exists(book.DigitalFileName),
            DigitalFileSizeBytes = book.DigitalFileSizeBytes,
            CategoryName = book.Category.Name,
            Authors = book.Authors.Select(link => link.Author.FullName).OrderBy(name => name).ToArray(),
            Copies = book.Copies.OrderBy(copy => copy.CopyCode).Select(copy => new BookCopyViewModel(copy.Id, copy.CopyCode, copy.Status.ToString())).ToArray()
        });
    }

    [HttpGet]
    public async Task<IActionResult> Create(CancellationToken cancellationToken)
    {
        var model = new BookFormViewModel();
        await PopulateOptionsAsync(model, cancellationToken);
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [RequestSizeLimit(60 * 1024 * 1024)]
    [RequestFormLimits(MultipartBodyLengthLimit = 60 * 1024 * 1024)]
    public async Task<IActionResult> Create(BookFormViewModel model, CancellationToken cancellationToken)
    {
        if (HasUnauthorizedDigitalPdfChange(model))
        {
            return Forbid();
        }

        await ValidateReferencesAsync(model, null, cancellationToken);
        if (!ModelState.IsValid)
        {
            await PopulateOptionsAsync(model, cancellationToken);
            return View(model);
        }

        var (coverImagePath, uploadErrorKey) = await SaveCoverImageAsync(model.CoverImage, cancellationToken);
        if (uploadErrorKey is not null)
        {
            ModelState.AddModelError(nameof(model.CoverImage), _localizer[uploadErrorKey].Value);
            await PopulateOptionsAsync(model, cancellationToken);
            return View(model);
        }

        DigitalPdfSaveResult? digitalPdfUpload = null;
        if (model.DigitalPdfFile is not null)
        {
            digitalPdfUpload = await _digitalPdfStorage.SaveAsync(model.DigitalPdfFile, cancellationToken);
            if (!digitalPdfUpload.Succeeded)
            {
                await DeleteManagedCoverIfUnreferencedAsync(coverImagePath, CancellationToken.None);
                ModelState.AddModelError(nameof(model.DigitalPdfFile), _localizer[digitalPdfUpload.ErrorKey ?? "DIGITAL_PDF_UPLOAD_FAILED"].Value);
                await PopulateOptionsAsync(model, cancellationToken);
                return View(model);
            }
        }

        var book = new Book
        {
            Isbn = model.Isbn.Trim(),
            Title = model.Title.Trim(),
            Description = model.Description?.Trim(),
            Publisher = model.Publisher?.Trim(),
            PublicationYear = model.PublicationYear,
            CoverImagePath = coverImagePath,
            DigitalFileName = digitalPdfUpload?.FileName,
            DigitalFileSizeBytes = digitalPdfUpload?.FileSizeBytes,
            CategoryId = model.CategoryId,
            Authors = model.AuthorIds.Distinct().Select(authorId => new BookAuthor { AuthorId = authorId }).ToList()
        };
        _dbContext.Books.Add(book);
        try
        {
            await _dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            await DeleteManagedCoverIfUnreferencedAsync(coverImagePath, CancellationToken.None);
            await _digitalPdfStorage.DeleteAsync(digitalPdfUpload?.FileName, CancellationToken.None);
            ModelState.AddModelError(nameof(model.Isbn), "A book with this ISBN already exists.");
            await PopulateOptionsAsync(model, cancellationToken);
            return View(model);
        }
        catch
        {
            await DeleteManagedCoverIfUnreferencedAsync(coverImagePath, CancellationToken.None);
            await _digitalPdfStorage.DeleteAsync(digitalPdfUpload?.FileName, CancellationToken.None);
            throw;
        }

        TempData["Success"] = "Book created successfully.";
        return RedirectToAction(nameof(Details), new { id = book.Id });
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id, CancellationToken cancellationToken)
    {
        var book = await _dbContext.Books.AsNoTracking().Include(item => item.Authors)
            .SingleOrDefaultAsync(item => item.Id == id, cancellationToken);
        if (book is null)
        {
            return NotFound();
        }

        var model = new BookFormViewModel
        {
            Id = book.Id,
            Isbn = book.Isbn,
            Title = book.Title,
            Description = book.Description,
            Publisher = book.Publisher,
            PublicationYear = book.PublicationYear,
            CurrentCoverImagePath = book.CoverImagePath,
            CurrentDigitalFileName = book.DigitalFileName,
            CurrentDigitalFileSizeBytes = book.DigitalFileSizeBytes,
            CurrentDigitalFileAvailable = _digitalPdfStorage.Exists(book.DigitalFileName),
            CategoryId = book.CategoryId,
            AuthorIds = book.Authors.Select(link => link.AuthorId).ToList()
        };
        await PopulateOptionsAsync(model, cancellationToken);
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [RequestSizeLimit(60 * 1024 * 1024)]
    [RequestFormLimits(MultipartBodyLengthLimit = 60 * 1024 * 1024)]
    public async Task<IActionResult> Edit(int id, BookFormViewModel model, CancellationToken cancellationToken)
    {
        if (id != model.Id)
        {
            return BadRequest();
        }

        if (HasUnauthorizedDigitalPdfChange(model))
        {
            return Forbid();
        }

        await ValidateReferencesAsync(model, id, cancellationToken);
        var book = await _dbContext.Books.Include(item => item.Authors).SingleOrDefaultAsync(item => item.Id == id, cancellationToken);
        if (book is null)
        {
            return NotFound();
        }

        model.CurrentCoverImagePath = book.CoverImagePath;
        SetCurrentDigitalPdf(model, book);
        if (!ModelState.IsValid)
        {
            await PopulateOptionsAsync(model, cancellationToken);
            return View(model);
        }

        var oldCoverImagePath = book.CoverImagePath;
        var (newCoverImagePath, uploadErrorKey) = await SaveCoverImageAsync(model.CoverImage, cancellationToken);
        if (uploadErrorKey is not null)
        {
            ModelState.AddModelError(nameof(model.CoverImage), _localizer[uploadErrorKey].Value);
            await PopulateOptionsAsync(model, cancellationToken);
            return View(model);
        }

        DigitalPdfSaveResult? digitalPdfUpload = null;
        if (model.DigitalPdfFile is not null)
        {
            digitalPdfUpload = await _digitalPdfStorage.SaveAsync(model.DigitalPdfFile, cancellationToken);
            if (!digitalPdfUpload.Succeeded)
            {
                await DeleteManagedCoverIfUnreferencedAsync(newCoverImagePath, CancellationToken.None);
                ModelState.AddModelError(nameof(model.DigitalPdfFile), _localizer[digitalPdfUpload.ErrorKey ?? "DIGITAL_PDF_UPLOAD_FAILED"].Value);
                await PopulateOptionsAsync(model, cancellationToken);
                return View(model);
            }
        }

        book.Isbn = model.Isbn.Trim();
        book.Title = model.Title.Trim();
        book.Description = model.Description?.Trim();
        book.Publisher = model.Publisher?.Trim();
        book.PublicationYear = model.PublicationYear;
        book.CoverImagePath = newCoverImagePath ?? (model.RemoveCoverImage ? null : oldCoverImagePath);
        var oldDigitalFileName = book.DigitalFileName;
        if (digitalPdfUpload is not null)
        {
            book.DigitalFileName = digitalPdfUpload.FileName;
            book.DigitalFileSizeBytes = digitalPdfUpload.FileSizeBytes;
        }
        else if (model.RemoveDigitalPdf)
        {
            book.DigitalFileName = null;
            book.DigitalFileSizeBytes = null;
        }
        book.CategoryId = model.CategoryId;
        _dbContext.BookAuthors.RemoveRange(book.Authors);
        book.Authors = model.AuthorIds.Distinct().Select(authorId => new BookAuthor { BookId = id, AuthorId = authorId }).ToList();
        await _dbContext.BookAuthors.AddRangeAsync(book.Authors, cancellationToken);
        try
        {
            await _dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            await DeleteManagedCoverIfUnreferencedAsync(newCoverImagePath, CancellationToken.None);
            await _digitalPdfStorage.DeleteAsync(digitalPdfUpload?.FileName, CancellationToken.None);
            model.CurrentCoverImagePath = oldCoverImagePath;
            ModelState.AddModelError(nameof(model.Isbn), "A book with this ISBN already exists.");
            await PopulateOptionsAsync(model, cancellationToken);
            return View(model);
        }
        catch
        {
            await DeleteManagedCoverIfUnreferencedAsync(newCoverImagePath, CancellationToken.None);
            await _digitalPdfStorage.DeleteAsync(digitalPdfUpload?.FileName, CancellationToken.None);
            throw;
        }

        if (!string.Equals(oldCoverImagePath, book.CoverImagePath, StringComparison.Ordinal))
        {
            await DeleteManagedCoverIfUnreferencedAsync(oldCoverImagePath, CancellationToken.None);
        }

        if (!string.Equals(oldDigitalFileName, book.DigitalFileName, StringComparison.Ordinal))
        {
            await _digitalPdfStorage.DeleteAsync(oldDigitalFileName, CancellationToken.None);
        }

        TempData["Success"] = "Book details updated.";
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpGet]
    [Authorize(Roles = "Admin,Librarian")]
    public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
    {
        var book = await _dbContext.Books.AsNoTracking().Include(item => item.Category)
            .SingleOrDefaultAsync(item => item.Id == id, cancellationToken);
        return book is null ? NotFound() : View(book);
    }

    [HttpPost, ActionName("Delete")]
    [Authorize(Roles = "Admin,Librarian")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(int id, CancellationToken cancellationToken)
    {
        var book = await _dbContext.Books.Include(item => item.Copies).Include(item => item.Authors)
            .SingleOrDefaultAsync(item => item.Id == id, cancellationToken);
        if (book is null)
        {
            return NotFound();
        }

        var hasReservations = await _dbContext.Reservations.AnyAsync(item => item.BookId == id, cancellationToken);
        var hasReadingHistory = await _dbContext.MemberBookReadingProgress.AnyAsync(item => item.BookId == id, cancellationToken);
        if (book.Copies.Count != 0 || hasReservations || hasReadingHistory)
        {
            TempData["Error"] = "This book has copies, reservation history, or digital reading history and cannot be deleted.";
            return RedirectToAction(nameof(Details), new { id });
        }

        var coverImagePath = book.CoverImagePath;
        _dbContext.BookAuthors.RemoveRange(book.Authors);
        _dbContext.Books.Remove(book);
        await _dbContext.SaveChangesAsync(cancellationToken);
        await DeleteManagedCoverIfUnreferencedAsync(coverImagePath, CancellationToken.None);
        TempData["Success"] = "Book deleted.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AddCopy(int id, string copyCode, CancellationToken cancellationToken)
    {
        var normalizedCode = copyCode?.Trim();
        if (string.IsNullOrWhiteSpace(normalizedCode) || normalizedCode.Length > 50)
        {
            TempData["Error"] = "Enter a copy code of 1–50 characters.";
            return RedirectToAction(nameof(Details), new { id });
        }

        var book = await _dbContext.Books.SingleOrDefaultAsync(item => item.Id == id, cancellationToken);
        if (book is null)
        {
            return NotFound();
        }
        if (await _dbContext.BookCopies.AnyAsync(copy => copy.CopyCode == normalizedCode, cancellationToken))
        {
            TempData["Error"] = "A copy with this code already exists.";
            return RedirectToAction(nameof(Details), new { id });
        }

        _dbContext.BookCopies.Add(new BookCopy { BookId = id, CopyCode = normalizedCode });
        await _dbContext.SaveChangesAsync(cancellationToken);
        TempData["Success"] = "Book copy added.";
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost]
    [Authorize(Roles = "Admin,Librarian")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> WithdrawCopy(int id, int bookId, CancellationToken cancellationToken)
    {
        var copy = await _dbContext.BookCopies.SingleOrDefaultAsync(item => item.Id == id && item.BookId == bookId, cancellationToken);
        if (copy is null)
        {
            return NotFound();
        }

        if (copy.Status is CopyStatus.Borrowed or CopyStatus.Reserved)
        {
            TempData["Error"] = "A checked-out or reserved copy cannot be withdrawn.";
        }
        else
        {
            copy.Status = CopyStatus.Withdrawn;
            await _dbContext.SaveChangesAsync(cancellationToken);
            TempData["Success"] = "Copy withdrawn; its history is preserved.";
        }

        return RedirectToAction(nameof(Details), new { id = bookId });
    }

    private async Task ValidateReferencesAsync(BookFormViewModel model, int? currentId, CancellationToken cancellationToken)
    {
        if (await _dbContext.Books.AnyAsync(book => book.Id != currentId && book.Isbn == model.Isbn.Trim(), cancellationToken))
        {
            ModelState.AddModelError(nameof(model.Isbn), "A book with this ISBN already exists.");
        }

        if (!await _dbContext.Categories.AnyAsync(category => category.Id == model.CategoryId, cancellationToken))
        {
            ModelState.AddModelError(nameof(model.CategoryId), "Select an existing category.");
        }

        var selectedAuthorIds = model.AuthorIds.Distinct().ToArray();
        if (selectedAuthorIds.Length != 0 && await _dbContext.Authors.CountAsync(author => selectedAuthorIds.Contains(author.Id), cancellationToken) != selectedAuthorIds.Length)
        {
            ModelState.AddModelError(nameof(model.AuthorIds), "One or more selected authors no longer exist.");
        }
    }

    private async Task PopulateOptionsAsync(BookFormViewModel model, CancellationToken cancellationToken)
    {
        model.Categories = await _dbContext.Categories.AsNoTracking().OrderBy(category => category.Name)
            .Select(category => new SelectListItem(category.Name, category.Id.ToString(), category.Id == model.CategoryId)).ToListAsync(cancellationToken);
        var selectedIds = model.AuthorIds.ToHashSet();
        model.AvailableAuthors = await _dbContext.Authors.AsNoTracking().OrderBy(author => author.FullName)
            .Select(author => new SelectListItem(author.FullName, author.Id.ToString(), selectedIds.Contains(author.Id))).ToListAsync(cancellationToken);
    }

    private bool HasUnauthorizedDigitalPdfChange(BookFormViewModel model) =>
        !User.IsInRole("Admin") && (model.DigitalPdfFile is not null || model.RemoveDigitalPdf);

    private void SetCurrentDigitalPdf(BookFormViewModel model, Book book)
    {
        model.CurrentDigitalFileName = book.DigitalFileName;
        model.CurrentDigitalFileSizeBytes = book.DigitalFileSizeBytes;
        model.CurrentDigitalFileAvailable = _digitalPdfStorage.Exists(book.DigitalFileName);
    }

    private async Task<(string? Path, string? ErrorKey)> SaveCoverImageAsync(IFormFile? file, CancellationToken cancellationToken)
    {
        if (file is null)
        {
            return (null, null);
        }

        if (file.Length == 0)
        {
            return (null, "BOOK_COVER_INVALID_TYPE");
        }

        if (file.Length > MaximumCoverImageSize)
        {
            return (null, "BOOK_COVER_TOO_LARGE");
        }

        var extension = Path.GetExtension(file.FileName).ToLowerInvariant();
        if (extension is not (".jpg" or ".jpeg" or ".png" or ".webp"))
        {
            return (null, "BOOK_COVER_INVALID_TYPE");
        }

        string? filePath = null;
        try
        {
            var header = new byte[12];
            var bytesRead = 0;
            await using (var input = file.OpenReadStream())
            {
                while (bytesRead < header.Length)
                {
                    var read = await input.ReadAsync(header.AsMemory(bytesRead), cancellationToken);
                    if (read == 0)
                    {
                        break;
                    }

                    bytesRead += read;
                }
            }

            if (!HasSupportedImageSignature(header, bytesRead, extension))
            {
                return (null, "BOOK_COVER_INVALID_TYPE");
            }

            var fileName = $"{Guid.NewGuid():N}{extension}";
            var directory = GetBookCoverDirectory();
            Directory.CreateDirectory(directory);
            filePath = Path.Combine(directory, fileName);
            await using (var input = file.OpenReadStream())
            await using (var output = new FileStream(filePath, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                await input.CopyToAsync(output, cancellationToken);
            }

            return ($"{BookCoverUploadPrefix}{fileName}", null);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            if (filePath is not null)
            {
                try
                {
                    System.IO.File.Delete(filePath);
                }
                catch (Exception cleanupException) when (cleanupException is IOException or UnauthorizedAccessException)
                {
                    _logger.LogWarning("A partial book cover could not be removed after upload failure ({ExceptionType}).", cleanupException.GetType().Name);
                }
            }

            _logger.LogWarning("Book cover upload failed during server-side file handling ({ExceptionType}).", exception.GetType().Name);
            return (null, "BOOK_COVER_UPLOAD_FAILED");
        }
    }

    private static bool HasSupportedImageSignature(byte[] header, int bytesRead, string extension) => extension switch
    {
        ".jpg" or ".jpeg" => bytesRead >= 3 && header[0] == 0xff && header[1] == 0xd8 && header[2] == 0xff,
        ".png" => bytesRead >= 8 && header.AsSpan(0, 8).SequenceEqual(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }),
        ".webp" => bytesRead >= 12 && header.AsSpan(0, 4).SequenceEqual("RIFF"u8) && header.AsSpan(8, 4).SequenceEqual("WEBP"u8),
        _ => false
    };

    private async Task DeleteManagedCoverIfUnreferencedAsync(string? imagePath, CancellationToken cancellationToken)
    {
        if (!TryGetManagedCoverPath(imagePath, out var filePath))
        {
            return;
        }

        try
        {
            if (await _dbContext.Books.AsNoTracking().AnyAsync(book => book.CoverImagePath == imagePath, cancellationToken))
            {
                return;
            }

            System.IO.File.Delete(filePath);
        }
        catch (Exception exception)
        {
            _logger.LogWarning("An unreferenced managed book cover could not be removed ({ExceptionType}).", exception.GetType().Name);
        }
    }

    private bool TryGetManagedCoverPath(string? imagePath, out string filePath)
    {
        filePath = string.Empty;
        if (string.IsNullOrWhiteSpace(imagePath) || !imagePath.StartsWith(BookCoverUploadPrefix, StringComparison.Ordinal))
        {
            return false;
        }

        var fileName = imagePath[BookCoverUploadPrefix.Length..];
        var extension = Path.GetExtension(fileName).ToLowerInvariant();
        if (Path.GetFileName(fileName) != fileName ||
            !Guid.TryParseExact(Path.GetFileNameWithoutExtension(fileName), "N", out _) ||
            extension is not (".jpg" or ".jpeg" or ".png" or ".webp"))
        {
            return false;
        }

        var directory = Path.GetFullPath(GetBookCoverDirectory());
        var fullPath = Path.GetFullPath(Path.Combine(directory, fileName));
        if (!fullPath.StartsWith(directory + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        filePath = fullPath;
        return true;
    }

    private string GetBookCoverDirectory() => Path.Combine(
        _environment.WebRootPath ?? Path.Combine(_environment.ContentRootPath, "wwwroot"),
        "uploads",
        "books");
}
