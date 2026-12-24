using LibraryManagementSystem.Data;
using LibraryManagementSystem.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace LibraryManagementSystem.Controllers;

[Authorize(Roles = "Admin")]
public sealed class DigitalBooksController : Controller
{
    private readonly ApplicationDbContext _dbContext;
    private readonly IDigitalPdfStorage _storage;

    public DigitalBooksController(ApplicationDbContext dbContext, IDigitalPdfStorage storage)
    {
        _dbContext = dbContext;
        _storage = storage;
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [RequestSizeLimit(54_525_952)]
    [RequestFormLimits(MultipartBodyLengthLimit = 53_477_376)]
    public async Task<IActionResult> Upload(int bookId, IFormFile? pdfFile, CancellationToken cancellationToken)
    {
        var book = await _dbContext.Books.SingleOrDefaultAsync(item => item.Id == bookId, cancellationToken);
        if (book is null)
        {
            return NotFound();
        }

        var result = await _storage.SaveAsync(pdfFile, cancellationToken);
        if (!result.Succeeded)
        {
            TempData["Error"] = result.ErrorKey ?? "DIGITAL_PDF_UPLOAD_FAILED";
            return RedirectToAction("Details", "Books", new { id = bookId });
        }

        var oldFileName = book.DigitalFileName;
        book.DigitalFileName = result.FileName;
        book.DigitalFileSizeBytes = result.FileSizeBytes;
        try
        {
            await _dbContext.SaveChangesAsync(cancellationToken);
        }
        catch
        {
            await _storage.DeleteAsync(result.FileName, CancellationToken.None);
            throw;
        }

        if (!string.Equals(oldFileName, book.DigitalFileName, StringComparison.Ordinal))
        {
            await _storage.DeleteAsync(oldFileName, CancellationToken.None);
        }

        TempData["Success"] = "DIGITAL_PDF_SAVED";
        return RedirectToAction("Details", "Books", new { id = bookId });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Remove(int bookId, CancellationToken cancellationToken)
    {
        var book = await _dbContext.Books.SingleOrDefaultAsync(item => item.Id == bookId, cancellationToken);
        if (book is null)
        {
            return NotFound();
        }

        var oldFileName = book.DigitalFileName;
        book.DigitalFileName = null;
        book.DigitalFileSizeBytes = null;
        await _dbContext.SaveChangesAsync(cancellationToken);
        await _storage.DeleteAsync(oldFileName, CancellationToken.None);
        TempData["Success"] = "DIGITAL_PDF_REMOVED";
        return RedirectToAction("Details", "Books", new { id = bookId });
    }
}