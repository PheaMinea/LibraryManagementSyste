using System.Security.Claims;
using LibraryManagementSystem.Data;
using LibraryManagementSystem.Services;
using LibraryManagementSystem.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace LibraryManagementSystem.Controllers;

[Authorize(Roles = "Admin,Librarian,Staff")]
public class FinesController : Controller
{
    private readonly ApplicationDbContext _dbContext;
    private readonly IBorrowingService _borrowingService;

    public FinesController(ApplicationDbContext dbContext, IBorrowingService borrowingService)
    {
        _dbContext = dbContext;
        _borrowingService = borrowingService;
    }

    public async Task<IActionResult> Index(bool unpaid = false, int page = 1, CancellationToken cancellationToken = default)
    {
        const int pageSize = 20;
        page = Math.Max(1, page);
        var fines = _dbContext.Fines.AsNoTracking()
            .Include(fine => fine.BorrowingDetail).ThenInclude(detail => detail.Borrowing).ThenInclude(borrowing => borrowing.Member)
            .Include(fine => fine.BorrowingDetail).ThenInclude(detail => detail.BookCopy).ThenInclude(copy => copy.Book)
            .AsQueryable();
        if (unpaid)
        {
            fines = fines.Where(fine => fine.AmountPaid < fine.Amount);
        }

        var total = await fines.CountAsync(cancellationToken);
        var rows = await fines.OrderByDescending(fine => fine.AssessedAtUtc).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(cancellationToken);
        ViewBag.Unpaid = unpaid;
        return View(new PageViewModel<FineListItemViewModel>
        {
            Items = rows.Select(fine => new FineListItemViewModel
            {
                Id = fine.Id,
                MemberName = fine.BorrowingDetail.Borrowing.Member.FullName,
                BookTitle = fine.BorrowingDetail.BookCopy.Book.Title,
                CopyCode = fine.BorrowingDetail.BookCopy.CopyCode,
                Amount = fine.Amount,
                AmountPaid = fine.AmountPaid,
                AssessedAtUtc = fine.AssessedAtUtc
            }).ToList(),
            Page = page,
            PageSize = pageSize,
            TotalItems = total
        });
    }

    public async Task<IActionResult> Details(int id, CancellationToken cancellationToken)
    {
        var fine = await LoadFineAsync(id, cancellationToken);
        return fine is null ? NotFound() : View(ToDetails(fine));
    }

    [HttpGet]
    public async Task<IActionResult> Pay(int id, CancellationToken cancellationToken)
    {
        var fine = await LoadFineAsync(id, cancellationToken);
        if (fine is null)
        {
            return NotFound();
        }

        if (fine.AmountPaid >= fine.Amount)
        {
            TempData["Error"] = "This fine is already fully paid.";
            return RedirectToAction(nameof(Details), new { id });
        }

        return View(ToPaymentViewModel(fine));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Pay(int id, FinePaymentViewModel model, CancellationToken cancellationToken)
    {
        if (id != model.FineId)
        {
            return BadRequest();
        }

        var fine = await LoadFineAsync(id, cancellationToken);
        if (fine is null)
        {
            return NotFound();
        }

        var balance = fine.Amount - fine.AmountPaid;
        if (balance <= 0)
        {
            return RedirectToAction(nameof(Details), new { id });
        }

        if (model.Amount > balance)
        {
            ModelState.AddModelError(nameof(model.Amount), $"Payment cannot exceed the outstanding balance of {balance:C}.");
        }

        if (!ModelState.IsValid)
        {
            PopulatePaymentViewModel(model, fine);
            return View(model);
        }

        try
        {
            await _borrowingService.RecordFinePaymentAsync(id, model.Amount, model.Reference,
                User.FindFirstValue(ClaimTypes.NameIdentifier), cancellationToken);
            TempData["Success"] = "Fine payment recorded.";
            return RedirectToAction(nameof(Details), new { id });
        }
        catch (InvalidOperationException exception)
        {
            ModelState.AddModelError(string.Empty, exception.Message);
            PopulatePaymentViewModel(model, fine);
            return View(model);
        }
    }

    private Task<Models.Fine?> LoadFineAsync(int id, CancellationToken cancellationToken) => _dbContext.Fines.AsNoTracking()
        .Include(fine => fine.BorrowingDetail).ThenInclude(detail => detail.Borrowing).ThenInclude(borrowing => borrowing.Member)
        .Include(fine => fine.BorrowingDetail).ThenInclude(detail => detail.BookCopy).ThenInclude(copy => copy.Book)
        .Include(fine => fine.Payments)
        .SingleOrDefaultAsync(fine => fine.Id == id, cancellationToken);

    private static FineDetailsViewModel ToDetails(Models.Fine fine) => new()
    {
        Id = fine.Id,
        BorrowingDetailId = fine.BorrowingDetailId,
        MemberName = fine.BorrowingDetail.Borrowing.Member.FullName,
        BookTitle = fine.BorrowingDetail.BookCopy.Book.Title,
        CopyCode = fine.BorrowingDetail.BookCopy.CopyCode,
        Amount = fine.Amount,
        AmountPaid = fine.AmountPaid,
        AssessedAtUtc = fine.AssessedAtUtc,
        Notes = fine.Notes,
        Payments = fine.Payments.OrderBy(payment => payment.PaidAtUtc)
            .Select(payment => new DTOs.FinePaymentDto(payment.Id, payment.Amount, payment.PaidAtUtc, payment.Reference)).ToList()
    };

    private static FinePaymentViewModel ToPaymentViewModel(Models.Fine fine) => new()
    {
        FineId = fine.Id,
        Balance = fine.Amount - fine.AmountPaid,
        MemberName = fine.BorrowingDetail.Borrowing.Member.FullName,
        BookTitle = fine.BorrowingDetail.BookCopy.Book.Title
    };

    private static void PopulatePaymentViewModel(FinePaymentViewModel model, Models.Fine fine)
    {
        model.Balance = fine.Amount - fine.AmountPaid;
        model.MemberName = fine.BorrowingDetail.Borrowing.Member.FullName;
        model.BookTitle = fine.BorrowingDetail.BookCopy.Book.Title;
    }
}