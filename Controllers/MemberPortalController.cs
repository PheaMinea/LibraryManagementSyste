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
public class MemberPortalController : Controller
{
    private readonly ApplicationDbContext _dbContext;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly IBorrowingService _borrowingService;
    private readonly ITelegramNotificationService _telegramNotificationService;

    public MemberPortalController(
        ApplicationDbContext dbContext,
        UserManager<ApplicationUser> userManager,
        IBorrowingService borrowingService,
        ITelegramNotificationService telegramNotificationService)
    {
        _dbContext = dbContext;
        _userManager = userManager;
        _borrowingService = borrowingService;
        _telegramNotificationService = telegramNotificationService;
    }

    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        var member = await GetCurrentMemberAsync(cancellationToken);
        if (member is null || !member.IsActive)
        {
            return Forbid();
        }

        var now = DateTime.UtcNow;
        var activeBorrowings = await _dbContext.BorrowingDetails.AsNoTracking()
            .CountAsync(detail => detail.Borrowing.MemberId == member.Id && detail.ReturnedAtUtc == null, cancellationToken);
        var activeReservations = await _dbContext.Reservations.AsNoTracking()
            .CountAsync(reservation => reservation.MemberId == member.Id &&
                                       (reservation.Status == ReservationStatus.Waiting || reservation.Status == ReservationStatus.ReadyForPickup),
                cancellationToken);
        var borrowings = await _dbContext.BorrowingDetails.AsNoTracking()
            .Where(detail => detail.Borrowing.MemberId == member.Id)
            .OrderByDescending(detail => detail.Borrowing.BorrowedAtUtc)
            .Take(8)
            .Select(detail => new MemberBorrowingViewModel(
                detail.BookCopy.Book.Title,
                detail.BookCopy.CopyCode,
                detail.Borrowing.BorrowedAtUtc,
                detail.Borrowing.DueAtUtc,
                detail.ReturnedAtUtc,
                detail.ReturnedAtUtc.HasValue ? "Returned" : detail.Borrowing.DueAtUtc < now ? "Overdue" : "Borrowed"))
            .ToListAsync(cancellationToken);
        var reservationRows = await _dbContext.Reservations.AsNoTracking()
            .Where(reservation => reservation.MemberId == member.Id)
            .OrderByDescending(reservation => reservation.ReservedAtUtc)
            .Take(8)
            .Select(reservation => new
            {
                reservation.Id,
                reservation.BookId,
                reservation.Book.Title,
                reservation.ReservedAtUtc,
                reservation.Status,
                reservation.NotifiedAtUtc,
                reservation.NotificationMessage
            })
            .ToListAsync(cancellationToken);
        var reservations = reservationRows.Select(reservation => new MemberReservationViewModel(
            reservation.Id,
            reservation.BookId,
            reservation.Title,
            reservation.ReservedAtUtc,
            reservation.Status.ToString(),
            reservation.NotifiedAtUtc,
            reservation.NotificationMessage,
            reservation.Status is ReservationStatus.Waiting or ReservationStatus.ReadyForPickup)).ToList();
        var fines = await _dbContext.Fines.AsNoTracking()
            .Where(fine => fine.BorrowingDetail.Borrowing.MemberId == member.Id)
            .OrderByDescending(fine => fine.AssessedAtUtc)
            .Take(5)
            .Select(fine => new MemberFineViewModel(
                fine.BorrowingDetail.BookCopy.Book.Title,
                fine.Amount,
                fine.AmountPaid,
                fine.AssessedAtUtc))
            .ToListAsync(cancellationToken);
        var outstandingFines = await _dbContext.Fines.AsNoTracking()
            .Where(fine => fine.BorrowingDetail.Borrowing.MemberId == member.Id)
            .SumAsync(fine => (decimal?)(fine.Amount - fine.AmountPaid), cancellationToken) ?? 0m;
        var continueReading = await _dbContext.MemberBookReadingProgress.AsNoTracking()
            .Where(progress => progress.MemberId == member.Id && progress.Book.DigitalFileName != null)
            .OrderByDescending(progress => progress.LastReadAtUtc)
            .Take(4)
            .Select(progress => new MemberContinueReadingViewModel(
                progress.BookId,
                progress.Book.Title,
                progress.Book.CoverImagePath,
                progress.Book.Category.Name,
                progress.PageNumber,
                progress.LastReadAtUtc))
            .ToListAsync(cancellationToken);

        return View(new MemberDashboardViewModel
        {
            FullName = member.FullName,
            MemberNumber = member.MemberNumber,
            ActiveBorrowings = activeBorrowings,
            ActiveReservations = activeReservations,
            OutstandingFines = outstandingFines,
            RecentBorrowings = borrowings,
            Reservations = reservations,
            RecentFines = fines,
            ContinueReading = continueReading
        });
    }

    public async Task<IActionResult> History(CancellationToken cancellationToken)
    {
        var member = await GetCurrentMemberAsync(cancellationToken);
        if (member is null || !member.IsActive)
        {
            return Forbid();
        }

        var now = DateTime.UtcNow;
        var borrowings = await _dbContext.BorrowingDetails.AsNoTracking()
            .Where(detail => detail.Borrowing.MemberId == member.Id)
            .OrderByDescending(detail => detail.Borrowing.BorrowedAtUtc)
            .Select(detail => new MemberBorrowingViewModel(
                detail.BookCopy.Book.Title,
                detail.BookCopy.CopyCode,
                detail.Borrowing.BorrowedAtUtc,
                detail.Borrowing.DueAtUtc,
                detail.ReturnedAtUtc,
                detail.ReturnedAtUtc.HasValue ? "Returned" : detail.Borrowing.DueAtUtc < now ? "Overdue" : "Borrowed"))
            .ToListAsync(cancellationToken);

        return View(new MemberHistoryViewModel { FullName = member.FullName, Borrowings = borrowings });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Reserve(int bookId, CancellationToken cancellationToken)
    {
        var member = await GetCurrentMemberAsync(cancellationToken);
        if (member is null || !member.IsActive)
        {
            return Forbid();
        }

        try
        {
            await _borrowingService.ReserveAsync(member.Id, bookId, cancellationToken);
            TempData["Success"] = "Your reservation has been placed.";
        }
        catch (InvalidOperationException exception)
        {
            TempData["Error"] = exception.Message;
        }

        return RedirectToAction("Details", "Catalog", new { id = bookId });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CancelReservation(int id, CancellationToken cancellationToken)
    {
        var member = await GetCurrentMemberAsync(cancellationToken);
        if (member is null || !member.IsActive)
        {
            return Forbid();
        }

        try
        {
            await _borrowingService.CancelReservationAsync(id, member.Id, cancellationToken);
            TempData["Success"] = "Your reservation was cancelled.";
        }
        catch (InvalidOperationException exception)
        {
            TempData["Error"] = exception.Message;
        }

        return RedirectToAction(nameof(Index));
    }

    private async Task<Member?> GetCurrentMemberAsync(CancellationToken cancellationToken)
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
            return linkedMember;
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
        if (matchingMembers.Count > 1 || matchingMembers.SingleOrDefault() is { ApplicationUserId: not null } alreadyLinked && alreadyLinked.ApplicationUserId != userId)
        {
            return null;
        }

        var member = matchingMembers.SingleOrDefault();
        var isNewMember = member is null;
        if (member is null)
        {
            member = new Member
            {
                MemberNumber = $"M-{Guid.NewGuid():N}"[..30],
                FullName = string.IsNullOrWhiteSpace(user.DisplayName) ? user.Email : user.DisplayName,
                Email = user.Email,
                JoinedAtUtc = DateTime.UtcNow,
                IsActive = true
            };
            _dbContext.Members.Add(member);
        }

        member.ApplicationUserId = userId;
        await _dbContext.SaveChangesAsync(cancellationToken);
        if (isNewMember)
        {
            await _telegramNotificationService.QueueMemberRegisteredAsync(member.Id, member.JoinedAtUtc, CancellationToken.None);
        }

        return member;
    }
}