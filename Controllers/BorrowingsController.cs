using System.Security.Claims;
using LibraryManagementSystem.Data;
using LibraryManagementSystem.Models;
using LibraryManagementSystem.Services;
using LibraryManagementSystem.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace LibraryManagementSystem.Controllers;

[Authorize(Roles = "Admin,Librarian,Staff")]
public class BorrowingsController : Controller
{
    private readonly ApplicationDbContext _dbContext;
    private readonly IBorrowingService _borrowingService;

    public BorrowingsController(ApplicationDbContext dbContext, IBorrowingService borrowingService)
    {
        _dbContext = dbContext;
        _borrowingService = borrowingService;
    }

    public async Task<IActionResult> Index(string? search, int page = 1, CancellationToken cancellationToken = default)
    {
        const int pageSize = 20;
        page = Math.Max(1, page);
        var borrowings = _dbContext.Borrowings.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            borrowings = borrowings.Where(borrowing => borrowing.Member.FullName.Contains(term) || borrowing.Member.MemberNumber.Contains(term));
        }

        var total = await borrowings.CountAsync(cancellationToken);
        var rows = await borrowings.OrderByDescending(borrowing => borrowing.BorrowedAtUtc)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .Select(borrowing => new BorrowingListItemViewModel
            {
                Id = borrowing.Id,
                MemberName = borrowing.Member.FullName,
                BorrowedAtUtc = borrowing.BorrowedAtUtc,
                DueAtUtc = borrowing.DueAtUtc,
                Status = borrowing.Status,
                ItemCount = borrowing.Details.Count,
                OutstandingItems = borrowing.Details.Count(detail => detail.ReturnedAtUtc == null)
            }).ToListAsync(cancellationToken);
        return View(new PageViewModel<BorrowingListItemViewModel>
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
        var borrowing = await _dbContext.Borrowings.AsNoTracking()
            .Include(item => item.Member)
            .Include(item => item.Details).ThenInclude(detail => detail.BookCopy).ThenInclude(copy => copy.Book)
            .Include(item => item.Details).ThenInclude(detail => detail.Fine)
            .SingleOrDefaultAsync(item => item.Id == id, cancellationToken);
        return borrowing is null
            ? NotFound()
            : View(new BorrowingDetailsViewModel
            {
                Id = borrowing.Id,
                MemberId = borrowing.MemberId,
                MemberName = borrowing.Member.FullName,
                BorrowedAtUtc = borrowing.BorrowedAtUtc,
                DueAtUtc = borrowing.DueAtUtc,
                Status = borrowing.Status,
                Details = borrowing.Details.Select(detail => new BorrowingDetailViewModel(
                    detail.Id, detail.BookCopy.Book.Title, detail.BookCopy.CopyCode, detail.ReturnedAtUtc, detail.Fine)).ToList()
            });
    }

    [HttpGet]
    public async Task<IActionResult> Create(CancellationToken cancellationToken)
    {
        var model = new BorrowingCreateViewModel();
        await PopulateOptionsAsync(model, cancellationToken);
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(BorrowingCreateViewModel model, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            await PopulateOptionsAsync(model, cancellationToken);
            return View(model);
        }

        try
        {
            var id = await _borrowingService.BorrowAsync(model.MemberId, model.BookCopyIds,
                User.FindFirstValue(ClaimTypes.NameIdentifier), cancellationToken);
            TempData["Success"] = "Checkout recorded successfully.";
            return RedirectToAction(nameof(Details), new { id });
        }
        catch (InvalidOperationException exception)
        {
            ModelState.AddModelError(string.Empty, exception.Message);
            await PopulateOptionsAsync(model, cancellationToken);
            return View(model);
        }
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Return(int id, List<int> detailIds, CancellationToken cancellationToken)
    {
        var selectedIds = detailIds.Distinct().ToArray();
        if (selectedIds.Length == 0 || selectedIds.Length != detailIds.Count ||
            await _dbContext.BorrowingDetails.CountAsync(detail => detail.BorrowingId == id && selectedIds.Contains(detail.Id) && detail.ReturnedAtUtc == null, cancellationToken) != selectedIds.Length)
        {
            TempData["Error"] = "Select only unreturned items from this borrowing record.";
            return RedirectToAction(nameof(Details), new { id });
        }

        try
        {
            await _borrowingService.ReturnAsync(selectedIds, cancellationToken);
            TempData["Success"] = "Selected book copies returned. Any overdue fine was assessed.";
        }
        catch (InvalidOperationException exception)
        {
            TempData["Error"] = exception.Message;
        }

        return RedirectToAction(nameof(Details), new { id });
    }

    private async Task PopulateOptionsAsync(BorrowingCreateViewModel model, CancellationToken cancellationToken)
    {
        model.Members = await _dbContext.Members.AsNoTracking().Where(member => member.IsActive).OrderBy(member => member.FullName)
            .Select(member => new SelectListItem($"{member.FullName} ({member.MemberNumber})", member.Id.ToString(), member.Id == model.MemberId))
            .ToListAsync(cancellationToken);
        var selectedIds = model.BookCopyIds.ToHashSet();
        model.AvailableCopies = await _dbContext.BookCopies.AsNoTracking()
            .Where(copy => copy.Status == CopyStatus.Available)
            .OrderBy(copy => copy.Book.Title).ThenBy(copy => copy.CopyCode)
            .Select(copy => new SelectListItem($"{copy.Book.Title} — {copy.CopyCode}", copy.Id.ToString(), selectedIds.Contains(copy.Id)))
            .ToListAsync(cancellationToken);
    }
}