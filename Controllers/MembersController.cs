using LibraryManagementSystem.Data;
using LibraryManagementSystem.Models;
using LibraryManagementSystem.Services;
using LibraryManagementSystem.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace LibraryManagementSystem.Controllers;

[Authorize(Roles = "Admin,Librarian,Staff")]
public class MembersController : Controller
{
    private const string MemberViewsPath = "~/Views/Roles/Members/";
    private readonly ApplicationDbContext _dbContext;
    private readonly ITelegramNotificationService _telegramNotificationService;
    private readonly ILogger<MembersController> _logger;

    public MembersController(
        ApplicationDbContext dbContext,
        ITelegramNotificationService telegramNotificationService,
        ILogger<MembersController> logger)
    {
        _dbContext = dbContext;
        _telegramNotificationService = telegramNotificationService;
        _logger = logger;
    }

    public async Task<IActionResult> Index(string? search, int page = 1, CancellationToken cancellationToken = default)
    {
        const int pageSize = 20;
        page = Math.Max(1, page);
        var members = _dbContext.Members.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            members = members.Where(member => member.MemberNumber.Contains(term) || member.FullName.Contains(term) || member.Email.Contains(term));
        }

        var total = await members.CountAsync(cancellationToken);
        var rows = await members.OrderBy(member => member.FullName).Skip((page - 1) * pageSize).Take(pageSize)
            .Select(member => new MemberListItemViewModel
            {
                Id = member.Id,
                MemberNumber = member.MemberNumber,
                FullName = member.FullName,
                Email = member.Email,
                IsActive = member.IsActive,
                CurrentLoans = member.Borrowings.SelectMany(borrowing => borrowing.Details).Count(detail => detail.ReturnedAtUtc == null)
            }).ToListAsync(cancellationToken);
        return View($"{MemberViewsPath}Index.cshtml", new PageViewModel<MemberListItemViewModel>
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
        var member = await _dbContext.Members.AsNoTracking().SingleOrDefaultAsync(item => item.Id == id, cancellationToken);
        if (member is null)
        {
            return NotFound();
        }

        var borrowings = await _dbContext.BorrowingDetails.AsNoTracking()
            .Where(detail => detail.Borrowing.MemberId == id)
            .OrderByDescending(detail => detail.Borrowing.BorrowedAtUtc)
            .Select(detail => new MemberBorrowingItemViewModel(
                detail.BorrowingId,
                detail.BookCopy.Book.Title,
                detail.BookCopy.CopyCode,
                detail.Borrowing.BorrowedAtUtc,
                detail.Borrowing.DueAtUtc,
                detail.ReturnedAtUtc))
            .ToListAsync(cancellationToken);
        var fines = await _dbContext.Fines.AsNoTracking()
            .Where(fine => fine.BorrowingDetail.Borrowing.MemberId == id)
            .OrderByDescending(fine => fine.AssessedAtUtc)
            .Select(fine => new MemberFineItemViewModel(fine.Id, fine.Amount, fine.AmountPaid, fine.AssessedAtUtc, fine.Notes))
            .ToListAsync(cancellationToken);

        return View($"{MemberViewsPath}Details.cshtml", new MemberDetailsViewModel
        {
            Id = member.Id,
            MemberNumber = member.MemberNumber,
            FullName = member.FullName,
            Email = member.Email,
            PhoneNumber = member.PhoneNumber,
            Address = member.Address,
            JoinedAtUtc = member.JoinedAtUtc,
            IsActive = member.IsActive,
            BorrowingLimit = member.BorrowingLimit,
            Borrowings = borrowings,
            Fines = fines
        });
    }

    [HttpGet]
    public IActionResult Create() => View($"{MemberViewsPath}Create.cshtml", new MemberFormViewModel());

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(MemberFormViewModel model, CancellationToken cancellationToken)
    {
        await ValidateUniqueFieldsAsync(model, null, cancellationToken);
        if (!ModelState.IsValid)
        {
            return View($"{MemberViewsPath}Create.cshtml", model);
        }

        var member = new Member
        {
            MemberNumber = model.MemberNumber.Trim(),
            FullName = model.FullName.Trim(),
            Email = model.Email.Trim(),
            PhoneNumber = model.PhoneNumber?.Trim(),
            Address = model.Address?.Trim(),
            BorrowingLimit = model.BorrowingLimit,
            IsActive = model.IsActive
        };
        _dbContext.Members.Add(member);
        try
        {
            await _dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            if (!await MemberNumberExistsAsync(model.MemberNumber, null, cancellationToken))
            {
                throw;
            }

            ModelState.AddModelError(nameof(model.MemberNumber), "A member with this number already exists.");
            return View($"{MemberViewsPath}Create.cshtml", model);
        }

        await _telegramNotificationService.QueueMemberRegisteredAsync(member.Id, member.JoinedAtUtc, CancellationToken.None);
        TempData["Success"] = "Member created.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id, CancellationToken cancellationToken)
    {
        var member = await _dbContext.Members.AsNoTracking().SingleOrDefaultAsync(item => item.Id == id, cancellationToken);
        return member is null ? NotFound() : View($"{MemberViewsPath}Edit.cshtml", ToForm(member));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, MemberFormViewModel model, CancellationToken cancellationToken)
    {
        if (id != model.Id)
        {
            return BadRequest();
        }

        if (!ModelState.IsValid)
        {
            return View($"{MemberViewsPath}Edit.cshtml", model);
        }

        await ValidateUniqueFieldsAsync(model, id, cancellationToken);
        if (!ModelState.IsValid)
        {
            return View($"{MemberViewsPath}Edit.cshtml", model);
        }

        var member = await _dbContext.Members.SingleOrDefaultAsync(item => item.Id == id, cancellationToken);
        if (member is null)
        {
            return NotFound();
        }

        member.MemberNumber = model.MemberNumber.Trim();
        member.FullName = model.FullName.Trim();
        member.Email = model.Email.Trim();
        member.PhoneNumber = model.PhoneNumber?.Trim();
        member.Address = model.Address?.Trim();
        member.BorrowingLimit = model.BorrowingLimit;
        member.IsActive = model.IsActive;
        try
        {
            await _dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception)
        {
            _logger.LogError(exception, "Failed to update member {MemberId}.", id);
            ModelState.AddModelError(string.Empty, "The member changes could not be saved. Please review the entered information and try again.");
            return View($"{MemberViewsPath}Edit.cshtml", model);
        }

        TempData["Success"] = "Member details updated.";
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpGet]
    [Authorize(Roles = "Admin,Librarian")]
    public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
    {
        var member = await _dbContext.Members.AsNoTracking().SingleOrDefaultAsync(item => item.Id == id, cancellationToken);
        return member is null ? NotFound() : View($"{MemberViewsPath}Delete.cshtml", member);
    }

    [HttpPost, ActionName("Delete")]
    [Authorize(Roles = "Admin,Librarian")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(int id, CancellationToken cancellationToken)
    {
        var member = await _dbContext.Members.SingleOrDefaultAsync(item => item.Id == id, cancellationToken);
        if (member is null)
        {
            return NotFound();
        }

        if (await _dbContext.Borrowings.AnyAsync(item => item.MemberId == id, cancellationToken) ||
            await _dbContext.Reservations.AnyAsync(item => item.MemberId == id, cancellationToken))
        {
            TempData["Error"] = "This member has borrowing or reservation history and cannot be deleted. Deactivate the member instead.";
            return RedirectToAction(nameof(Details), new { id });
        }

        _dbContext.Members.Remove(member);
        await _dbContext.SaveChangesAsync(cancellationToken);
        TempData["Success"] = "Member deleted.";
        return RedirectToAction(nameof(Index));
    }

    private async Task ValidateUniqueFieldsAsync(MemberFormViewModel model, int? currentId, CancellationToken cancellationToken)
    {
        if (await MemberNumberExistsAsync(model.MemberNumber, currentId, cancellationToken))
        {
            ModelState.AddModelError(nameof(model.MemberNumber), "A member with this number already exists.");
        }

        var normalizedEmail = model.Email.Trim().ToUpperInvariant();
        if (await _dbContext.Members.AnyAsync(member => member.Id != currentId && member.Email.ToUpper() == normalizedEmail, cancellationToken))
        {
            ModelState.AddModelError(nameof(model.Email), "A member with this email already exists.");
        }
    }

    private async Task<bool> MemberNumberExistsAsync(string memberNumber, int? excludedMemberId, CancellationToken cancellationToken)
    {
        var normalizedNumber = memberNumber.Trim();
        var members = _dbContext.Members.AsNoTracking().Where(member => member.MemberNumber == normalizedNumber);
        if (excludedMemberId.HasValue)
        {
            members = members.Where(member => member.Id != excludedMemberId.Value);
        }

        return await members.AnyAsync(cancellationToken);
    }

    private static MemberFormViewModel ToForm(Member member) => new()
    {
        Id = member.Id,
        MemberNumber = member.MemberNumber,
        FullName = member.FullName,
        Email = member.Email,
        PhoneNumber = member.PhoneNumber,
        Address = member.Address,
        BorrowingLimit = member.BorrowingLimit,
        IsActive = member.IsActive
    };
}