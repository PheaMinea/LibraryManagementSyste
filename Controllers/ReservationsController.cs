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
public class ReservationsController : Controller
{
    private readonly ApplicationDbContext _dbContext;
    private readonly IBorrowingService _borrowingService;
    private readonly ILogger<ReservationsController> _logger;

    public ReservationsController(ApplicationDbContext dbContext, IBorrowingService borrowingService, ILogger<ReservationsController> logger)
    {
        _dbContext = dbContext;
        _borrowingService = borrowingService;
        _logger = logger;
    }

    public async Task<IActionResult> Index(string? search, int page = 1, CancellationToken cancellationToken = default)
    {
        const int pageSize = 20;
        page = Math.Max(1, page);
        var reservations = _dbContext.Reservations.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            reservations = reservations.Where(item => item.Member.FullName.Contains(term) || item.Member.MemberNumber.Contains(term) || item.Book.Title.Contains(term));
        }

        var total = await reservations.CountAsync(cancellationToken);
        var rows = await reservations.OrderByDescending(item => item.ReservedAtUtc).Skip((page - 1) * pageSize).Take(pageSize)
            .Select(item => new ReservationListItemViewModel
            {
                Id = item.Id,
                MemberName = item.Member.FullName,
                MemberNumber = item.Member.MemberNumber,
                BookTitle = item.Book.Title,
                ReservedAtUtc = item.ReservedAtUtc,
                Status = item.Status,
                NotificationMessage = item.NotificationMessage
            }).ToListAsync(cancellationToken);
        return View(new PageViewModel<ReservationListItemViewModel>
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
        var reservation = await _dbContext.Reservations.AsNoTracking()
            .Include(item => item.Member).Include(item => item.Book).Include(item => item.BookCopy)
            .SingleOrDefaultAsync(item => item.Id == id, cancellationToken);
        if (reservation is null)
        {
            return NotFound();
        }

        var copies = await _dbContext.BookCopies.AsNoTracking()
            .Where(copy => copy.BookId == reservation.BookId)
            .Select(copy => new { copy.Id, copy.Status })
            .ToListAsync(cancellationToken);
        var copyIds = copies.Select(copy => copy.Id).ToArray();
        var activeLoanCopyIds = await _dbContext.BorrowingDetails.AsNoTracking()
            .Where(detail => copyIds.Contains(detail.BookCopyId) && detail.ReturnedAtUtc == null)
            .Select(detail => detail.BookCopyId)
            .Distinct()
            .ToListAsync(cancellationToken);
        var activeReservationCopyIds = await _dbContext.Reservations.AsNoTracking()
            .Where(item => item.BookCopyId != null && copyIds.Contains(item.BookCopyId.Value) &&
                           (item.Status == ReservationStatus.Waiting || item.Status == ReservationStatus.ReadyForPickup))
            .Select(item => item.BookCopyId!.Value)
            .Distinct()
            .ToListAsync(cancellationToken);
        var activeLoanCopies = activeLoanCopyIds.ToHashSet();
        var activeReservationCopies = activeReservationCopyIds.ToHashSet();
        var availableCopies = copies.Count(copy => copy.Status == CopyStatus.Available &&
                                                   !activeLoanCopies.Contains(copy.Id) &&
                                                   !activeReservationCopies.Contains(copy.Id));
        var borrowedCopies = copies.Count(copy => copy.Status == CopyStatus.Borrowed || activeLoanCopies.Contains(copy.Id));

        return View(new ReservationDetailsViewModel
        {
            Reservation = reservation,
            TotalCopies = copies.Count,
            AvailableCopies = availableCopies,
            BorrowedCopies = borrowedCopies,
            UnavailableCopies = copies.Count - availableCopies - borrowedCopies
        });
    }

    [HttpGet]
    public async Task<IActionResult> Create(CancellationToken cancellationToken)
    {
        var model = new ReservationCreateViewModel();
        await PopulateOptionsAsync(model, cancellationToken);
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(ReservationCreateViewModel model, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            await PopulateOptionsAsync(model, cancellationToken);
            return View(model);
        }

        try
        {
            var id = await _borrowingService.ReserveAsync(model.MemberId, model.BookId, cancellationToken);
            TempData["Success"] = "Reservation created. It is ready for pickup when a copy was available immediately.";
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
    public async Task<IActionResult> Cancel(int id, int memberId, CancellationToken cancellationToken)
    {
        try
        {
            await _borrowingService.CancelReservationAsync(id, memberId, cancellationToken);
            TempData["Success"] = "Reservation cancelled.";
        }
        catch (InvalidOperationException exception)
        {
            TempData["Error"] = exception.Message;
        }

        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost]
    [Authorize(Roles = "Admin")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Approve(int id, CancellationToken cancellationToken)
    {
        try
        {
            await _borrowingService.ApproveReservationAsync(id, cancellationToken);
            TempData["Success"] = "Reservation approved and ready for pickup.";
            _logger.LogInformation("Reservation {ReservationId} was approved by an Admin.", id);
        }
        catch (InvalidOperationException exception)
        {
            TempData["Error"] = exception.Message;
            _logger.LogWarning("Admin reservation approval was declined for reservation {ReservationId}: {Reason}.", id, exception.Message);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            TempData["Error"] = "RESERVATION_APPROVAL_FAILED";
            _logger.LogError("Reservation {ReservationId} approval failed with exception type {ExceptionType}; details omitted.", id, exception.GetType().Name);
        }

        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost]
    [Authorize(Roles = "Admin")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Reject(int id, CancellationToken cancellationToken)
    {
        try
        {
            await _borrowingService.RejectReservationAsync(id, cancellationToken);
            TempData["Success"] = "Reservation rejected and member notified.";
            _logger.LogInformation("Reservation {ReservationId} was rejected by an Admin.", id);
        }
        catch (InvalidOperationException exception)
        {
            TempData["Error"] = exception.Message;
            _logger.LogWarning("Admin reservation rejection was declined for reservation {ReservationId}: {Reason}.", id, exception.Message);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            TempData["Error"] = "RESERVATION_REJECTION_FAILED";
            _logger.LogError("Reservation {ReservationId} rejection failed with exception type {ExceptionType}; details omitted.", id, exception.GetType().Name);
        }

        return RedirectToAction(nameof(Details), new { id });
    }

    private async Task PopulateOptionsAsync(ReservationCreateViewModel model, CancellationToken cancellationToken)
    {
        model.Members = await _dbContext.Members.AsNoTracking().Where(member => member.IsActive).OrderBy(member => member.FullName)
            .Select(member => new SelectListItem($"{member.FullName} ({member.MemberNumber})", member.Id.ToString(), member.Id == model.MemberId))
            .ToListAsync(cancellationToken);
        model.Books = await _dbContext.Books.AsNoTracking().OrderBy(book => book.Title)
            .Select(book => new SelectListItem($"{book.Title} — {book.Isbn}", book.Id.ToString(), book.Id == model.BookId))
            .ToListAsync(cancellationToken);
    }
}