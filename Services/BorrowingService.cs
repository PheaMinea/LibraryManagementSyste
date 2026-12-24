using LibraryManagementSystem.Data;
using LibraryManagementSystem.Models;
using Microsoft.EntityFrameworkCore;

namespace LibraryManagementSystem.Services;

public class BorrowingService : IBorrowingService
{
    private readonly ApplicationDbContext _dbContext;
    private readonly ISystemSettingsService _settingsService;
    private readonly ITelegramNotificationService _telegramNotificationService;
    private readonly ILogger<BorrowingService> _logger;

    public BorrowingService(
        ApplicationDbContext dbContext,
        ISystemSettingsService settingsService,
        ITelegramNotificationService telegramNotificationService,
        ILogger<BorrowingService> logger)
    {
        _dbContext = dbContext;
        _settingsService = settingsService;
        _telegramNotificationService = telegramNotificationService;
        _logger = logger;
    }

    public async Task<int> BorrowAsync(int memberId, IReadOnlyCollection<int> bookCopyIds, string? processedByUserId, CancellationToken cancellationToken = default)
    {
        var settings = await _settingsService.GetLibrarySettingsAsync(cancellationToken);
        var copyIds = bookCopyIds.Distinct().ToArray();
        if (copyIds.Length == 0 || copyIds.Length != bookCopyIds.Count)
        {
            throw new InvalidOperationException("Select one or more different book copies.");
        }

        await using var transaction = await _dbContext.Database.BeginTransactionAsync(cancellationToken);
        var member = await _dbContext.Members.SingleOrDefaultAsync(item => item.Id == memberId, cancellationToken)
                     ?? throw new InvalidOperationException("The selected member does not exist.");
        if (!member.IsActive)
        {
            throw new InvalidOperationException("Inactive members cannot borrow books.");
        }

        var activeLoanCount = await _dbContext.BorrowingDetails
            .CountAsync(detail => detail.Borrowing.MemberId == memberId && detail.ReturnedAtUtc == null, cancellationToken);
        var loanLimit = Math.Min(member.BorrowingLimit, settings.MaximumBooksPerMember);
        if (activeLoanCount + copyIds.Length > loanLimit)
        {
            throw new InvalidOperationException($"This member may have at most {loanLimit} books checked out at once.");
        }

        var copies = await _dbContext.BookCopies.AsNoTracking()
            .Where(copy => copyIds.Contains(copy.Id))
            .ToListAsync(cancellationToken);
        if (copies.Count != copyIds.Length)
        {
            throw new InvalidOperationException("One or more selected copies could not be found.");
        }

        var reservations = await _dbContext.Reservations
            .Where(reservation => reservation.MemberId == memberId && reservation.Status == ReservationStatus.ReadyForPickup &&
                                  reservation.BookCopyId != null && copyIds.Contains(reservation.BookCopyId.Value))
            .AsNoTracking()
            .ToListAsync(cancellationToken);
        foreach (var copy in copies)
        {
            var memberReservation = reservations.FirstOrDefault(reservation => reservation.BookCopyId == copy.Id);
            if (copy.Status != CopyStatus.Available && !(copy.Status == CopyStatus.Reserved && memberReservation is not null))
            {
                throw new InvalidOperationException($"Copy {copy.CopyCode} is not available for this member.");
            }
        }

        foreach (var copy in copies)
        {
            var memberReservation = reservations.FirstOrDefault(reservation => reservation.BookCopyId == copy.Id);
            if (memberReservation is not null)
            {
                var reservationClaimed = await _dbContext.Reservations
                    .Where(reservation => reservation.Id == memberReservation.Id && reservation.MemberId == memberId &&
                                          reservation.BookCopyId == copy.Id && reservation.Status == ReservationStatus.ReadyForPickup)
                    .ExecuteUpdateAsync(update => update.SetProperty(reservation => reservation.Status, ReservationStatus.Fulfilled), cancellationToken);
                if (reservationClaimed != 1)
                {
                    throw new InvalidOperationException($"Copy {copy.CopyCode} is no longer available for this member.");
                }
            }

            var expectedStatus = copy.Status;
            var claimed = await _dbContext.BookCopies
                .Where(item => item.Id == copy.Id && item.Status == expectedStatus &&
                               !_dbContext.BorrowingDetails.Any(detail => detail.BookCopyId == item.Id && detail.ReturnedAtUtc == null) &&
                               !_dbContext.Reservations.Any(reservation => reservation.BookCopyId == item.Id &&
                                   (reservation.Status == ReservationStatus.Waiting || reservation.Status == ReservationStatus.ReadyForPickup)))
                .ExecuteUpdateAsync(update => update.SetProperty(item => item.Status, CopyStatus.Borrowed), cancellationToken);
            if (claimed != 1)
            {
                throw new InvalidOperationException($"Copy {copy.CopyCode} is no longer available for this member.");
            }
        }

        var now = DateTime.UtcNow;
        var borrowing = new Borrowing
        {
            MemberId = member.Id,
            BorrowedAtUtc = now,
            DueAtUtc = now.AddDays(Math.Max(1, settings.BorrowingDurationDays)),
            ProcessedByUserId = processedByUserId,
            Details = copies.Select(copy => new BorrowingDetail { BookCopyId = copy.Id }).ToList()
        };

        _dbContext.Borrowings.Add(borrowing);
        await _dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        await _telegramNotificationService.QueueBorrowNotificationsAsync(borrowing.Id, CancellationToken.None);
        return borrowing.Id;
    }

    public async Task ReturnAsync(IReadOnlyCollection<int> borrowingDetailIds, CancellationToken cancellationToken = default)
    {
        var settings = await _settingsService.GetLibrarySettingsAsync(cancellationToken);
        var detailIds = borrowingDetailIds.Distinct().ToArray();
        if (detailIds.Length == 0 || detailIds.Length != borrowingDetailIds.Count)
        {
            throw new InvalidOperationException("Select one or more different borrowed books to return.");
        }

        await using var transaction = await _dbContext.Database.BeginTransactionAsync(cancellationToken);
        var details = await _dbContext.BorrowingDetails
            .Include(detail => detail.Borrowing)
            .Include(detail => detail.BookCopy)
            .Where(detail => detailIds.Contains(detail.Id))
            .ToListAsync(cancellationToken);
        if (details.Count != detailIds.Length || details.Any(detail => detail.ReturnedAtUtc != null))
        {
            throw new InvalidOperationException("One or more selected books are already returned or no longer exist.");
        }

        var now = DateTime.UtcNow;
        var affectedBooks = new HashSet<int>();
        foreach (var detail in details)
        {
            detail.ReturnedAtUtc = now;
            detail.BookCopy.Status = CopyStatus.Available;
            affectedBooks.Add(detail.BookCopy.BookId);

            var overdueDays = Math.Max(0, (now.Date - detail.Borrowing.DueAtUtc.Date).Days);
            var fineAmount = decimal.Round(overdueDays * settings.FineRatePerDay, 2, MidpointRounding.AwayFromZero);
            if (fineAmount > 0)
            {
                _dbContext.Fines.Add(new Fine
                {
                    BorrowingDetailId = detail.Id,
                    Amount = fineAmount,
                    Notes = $"{overdueDays} overdue day(s) at {settings.FineRatePerDay:C} per day."
                });
            }
        }

        var borrowingIds = details.Select(detail => detail.BorrowingId).Distinct().ToArray();
        var borrowings = await _dbContext.Borrowings
            .Where(borrowing => borrowingIds.Contains(borrowing.Id))
            .ToListAsync(cancellationToken);
        foreach (var borrowing in borrowings)
        {
            var remainingCount = await _dbContext.BorrowingDetails
                .CountAsync(detail => detail.BorrowingId == borrowing.Id && detail.ReturnedAtUtc == null && !detailIds.Contains(detail.Id), cancellationToken);
            if (remainingCount == 0)
            {
                borrowing.Status = BorrowingStatus.Returned;
            }
        }

        await _dbContext.SaveChangesAsync(cancellationToken);
        foreach (var bookId in affectedBooks)
        {
            await PromoteReservationsAsync(bookId, now, cancellationToken);
        }

        await _dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        await _telegramNotificationService.QueueReturnNotificationsAsync(detailIds, CancellationToken.None);
    }

    public async Task<int> ReserveAsync(int memberId, int bookId, CancellationToken cancellationToken = default)
    {
        var settings = await _settingsService.GetLibrarySettingsAsync(cancellationToken);
        if (!settings.BookReservationEnabled)
        {
            throw new InvalidOperationException("Book reservations are currently disabled by the library.");
        }

        await using var transaction = await _dbContext.Database.BeginTransactionAsync(cancellationToken);
        var memberIsActive = await _dbContext.Members.AnyAsync(member => member.Id == memberId && member.IsActive, cancellationToken);
        if (!memberIsActive)
        {
            throw new InvalidOperationException("Only active members can reserve books.");
        }

        var bookExists = await _dbContext.Books.AnyAsync(book => book.Id == bookId, cancellationToken);
        if (!bookExists)
        {
            throw new InvalidOperationException("The selected book does not exist.");
        }

        var hasActiveReservation = await _dbContext.Reservations.AnyAsync(
            reservation => reservation.MemberId == memberId && reservation.BookId == bookId &&
                           (reservation.Status == ReservationStatus.Waiting || reservation.Status == ReservationStatus.ReadyForPickup),
            cancellationToken);
        if (hasActiveReservation)
        {
            throw new InvalidOperationException("This member already has an active reservation for the selected book.");
        }

        var hasWaitingMembers = await _dbContext.Reservations.AnyAsync(
            reservation => reservation.BookId == bookId && reservation.Status == ReservationStatus.Waiting,
            cancellationToken);
        var copyId = !hasWaitingMembers
            ? await TryReserveAvailableCopyAsync(bookId, cancellationToken)
            : null;
        var now = DateTime.UtcNow;
        var reservation = new Reservation
        {
            MemberId = memberId,
            BookId = bookId,
            ReservedAtUtc = now,
            Status = copyId is null ? ReservationStatus.Waiting : ReservationStatus.ReadyForPickup,
            BookCopyId = copyId,
            NotifiedAtUtc = copyId is null ? null : now,
            NotificationMessage = copyId is null ? null : "A copy is ready for pickup."
        };

        _dbContext.Reservations.Add(reservation);
        await _dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return reservation.Id;
    }

    public async Task ApproveReservationAsync(int reservationId, CancellationToken cancellationToken = default)
    {
        await using var transaction = await _dbContext.Database.BeginTransactionAsync(cancellationToken);
        var reservation = await _dbContext.Reservations.AsNoTracking()
            .Where(item => item.Id == reservationId)
            .Select(item => new { item.Status, item.BookId })
            .SingleOrDefaultAsync(cancellationToken)
            ?? throw new InvalidOperationException("The reservation could not be found.");
        if (reservation.Status != ReservationStatus.Waiting)
        {
            throw new InvalidOperationException("Only waiting reservations can be approved.");
        }

        var copyId = await TryReserveAvailableCopyAsync(reservation.BookId, cancellationToken);
        if (copyId is null)
        {
            var currentStatus = await _dbContext.Reservations.AsNoTracking()
                .Where(item => item.Id == reservationId)
                .Select(item => (ReservationStatus?)item.Status)
                .SingleOrDefaultAsync(cancellationToken);
            if (currentStatus is null)
            {
                throw new InvalidOperationException("The reservation could not be found.");
            }

            if (currentStatus != ReservationStatus.Waiting)
            {
                throw new InvalidOperationException("Only waiting reservations can be approved.");
            }

            throw new InvalidOperationException("No available copy for this book.");
        }

        var now = DateTime.UtcNow;
        var updated = await _dbContext.Reservations
            .Where(item => item.Id == reservationId && item.Status == ReservationStatus.Waiting)
            .ExecuteUpdateAsync(update => update
                .SetProperty(item => item.Status, ReservationStatus.ReadyForPickup)
                .SetProperty(item => item.BookCopyId, copyId)
                .SetProperty(item => item.NotifiedAtUtc, now)
                .SetProperty(item => item.NotificationMessage, "A copy is ready for pickup."), cancellationToken);
        if (updated != 1)
        {
            throw new InvalidOperationException("Only waiting reservations can be approved.");
        }

        await transaction.CommitAsync(cancellationToken);
        _logger.LogInformation("Reservation {ReservationId} was committed as ready for pickup with copy {BookCopyId}.", reservationId, copyId);
        try
        {
            await _telegramNotificationService.QueueReservationReadyAsync(reservationId, CancellationToken.None);
        }
        catch (Exception exception)
        {
            _logger.LogWarning("Reservation {ReservationId} was approved, but its Telegram notification could not be queued ({ExceptionType}).", reservationId, exception.GetType().Name);
        }
    }

    public async Task RejectReservationAsync(int reservationId, CancellationToken cancellationToken = default)
    {
        await using var transaction = await _dbContext.Database.BeginTransactionAsync(cancellationToken);
        var status = await _dbContext.Reservations.AsNoTracking()
            .Where(item => item.Id == reservationId)
            .Select(item => (ReservationStatus?)item.Status)
            .SingleOrDefaultAsync(cancellationToken);
        if (status is null)
        {
            throw new InvalidOperationException("The reservation could not be found.");
        }

        if (status != ReservationStatus.Waiting)
        {
            throw new InvalidOperationException("Only waiting reservations can be rejected.");
        }

        var now = DateTime.UtcNow;
        var updated = await _dbContext.Reservations
            .Where(item => item.Id == reservationId && item.Status == ReservationStatus.Waiting)
            .ExecuteUpdateAsync(update => update
                .SetProperty(item => item.Status, ReservationStatus.Cancelled)
                .SetProperty(item => item.NotifiedAtUtc, now)
                .SetProperty(item => item.NotificationMessage, "Your reservation was rejected by the library."), cancellationToken);
        if (updated != 1)
        {
            throw new InvalidOperationException("Only waiting reservations can be rejected.");
        }

        await transaction.CommitAsync(cancellationToken);
    }

    public async Task CancelReservationAsync(int reservationId, int memberId, CancellationToken cancellationToken = default)
    {
        await using var transaction = await _dbContext.Database.BeginTransactionAsync(cancellationToken);
        var reservation = await _dbContext.Reservations
            .Include(item => item.BookCopy)
            .SingleOrDefaultAsync(item => item.Id == reservationId && item.MemberId == memberId, cancellationToken)
            ?? throw new InvalidOperationException("The reservation could not be found for this member.");
        if (reservation.Status is not (ReservationStatus.Waiting or ReservationStatus.ReadyForPickup))
        {
            throw new InvalidOperationException("Only waiting or ready reservations can be cancelled.");
        }

        var bookId = reservation.BookId;
        reservation.Status = ReservationStatus.Cancelled;
        if (reservation.BookCopy?.Status == CopyStatus.Reserved)
        {
            reservation.BookCopy.Status = CopyStatus.Available;
        }

        await _dbContext.SaveChangesAsync(cancellationToken);
        await PromoteReservationsAsync(bookId, DateTime.UtcNow, cancellationToken);
        await _dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    public async Task RecordFinePaymentAsync(int fineId, decimal amount, string? reference, string? receivedByUserId, CancellationToken cancellationToken = default)
    {
        if (amount <= 0)
        {
            throw new InvalidOperationException("Payment amount must be greater than zero.");
        }

        await using var transaction = await _dbContext.Database.BeginTransactionAsync(cancellationToken);
        var fine = await _dbContext.Fines.AsNoTracking().SingleOrDefaultAsync(item => item.Id == fineId, cancellationToken)
                   ?? throw new InvalidOperationException("The fine could not be found.");
        var balance = fine.Amount - fine.AmountPaid;
        if (amount > balance)
        {
            throw new InvalidOperationException($"Payment exceeds the outstanding balance of {balance:C}.");
        }

        var updated = await _dbContext.Fines
            .Where(item => item.Id == fineId && item.Amount - item.AmountPaid >= amount)
            .ExecuteUpdateAsync(update => update.SetProperty(item => item.AmountPaid, item => item.AmountPaid + amount), cancellationToken);
        if (updated != 1)
        {
            throw new InvalidOperationException("The fine balance changed while this payment was being processed. Refresh the page and try again.");
        }

        _dbContext.FinePayments.Add(new FinePayment
        {
            FineId = fineId,
            Amount = amount,
            Reference = string.IsNullOrWhiteSpace(reference) ? null : reference.Trim(),
            ReceivedByUserId = receivedByUserId,
            PaidAtUtc = DateTime.UtcNow
        });
        await _dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    private async Task PromoteReservationsAsync(int bookId, DateTime now, CancellationToken cancellationToken)
    {
        var waitingReservations = await _dbContext.Reservations
            .Where(reservation => reservation.BookId == bookId && reservation.Status == ReservationStatus.Waiting)
            .OrderBy(reservation => reservation.ReservedAtUtc)
            .ThenBy(reservation => reservation.Id)
            .Select(reservation => reservation.Id)
            .ToListAsync(cancellationToken);
        foreach (var reservationId in waitingReservations)
        {
            var copyId = await TryReserveAvailableCopyAsync(bookId, cancellationToken);
            if (copyId is null)
            {
                return;
            }

            var updated = await _dbContext.Reservations
                .Where(reservation => reservation.Id == reservationId && reservation.Status == ReservationStatus.Waiting)
                .ExecuteUpdateAsync(update => update
                    .SetProperty(reservation => reservation.Status, ReservationStatus.ReadyForPickup)
                    .SetProperty(reservation => reservation.BookCopyId, copyId)
                    .SetProperty(reservation => reservation.NotifiedAtUtc, now)
                    .SetProperty(reservation => reservation.NotificationMessage, "A copy is ready for pickup."), cancellationToken);
            if (updated == 0)
            {
                await _dbContext.BookCopies
                    .Where(copy => copy.Id == copyId && copy.Status == CopyStatus.Reserved)
                    .ExecuteUpdateAsync(update => update.SetProperty(copy => copy.Status, CopyStatus.Available), cancellationToken);
            }
        }
    }

    private async Task<int?> TryReserveAvailableCopyAsync(int bookId, CancellationToken cancellationToken)
    {
        var availableCopyIds = await _dbContext.BookCopies.AsNoTracking()
            .Where(copy => copy.BookId == bookId && copy.Status == CopyStatus.Available &&
                           !_dbContext.BorrowingDetails.Any(detail => detail.BookCopyId == copy.Id && detail.ReturnedAtUtc == null) &&
                           !_dbContext.Reservations.Any(reservation => reservation.BookCopyId == copy.Id &&
                               (reservation.Status == ReservationStatus.Waiting || reservation.Status == ReservationStatus.ReadyForPickup)))
            .OrderBy(copy => copy.Id)
            .Select(copy => copy.Id)
            .ToListAsync(cancellationToken);
        foreach (var copyId in availableCopyIds)
        {
            var claimed = await _dbContext.BookCopies
                .Where(copy => copy.Id == copyId && copy.BookId == bookId && copy.Status == CopyStatus.Available &&
                               !_dbContext.BorrowingDetails.Any(detail => detail.BookCopyId == copy.Id && detail.ReturnedAtUtc == null) &&
                               !_dbContext.Reservations.Any(reservation => reservation.BookCopyId == copy.Id &&
                                   (reservation.Status == ReservationStatus.Waiting || reservation.Status == ReservationStatus.ReadyForPickup)))
                .ExecuteUpdateAsync(update => update.SetProperty(copy => copy.Status, CopyStatus.Reserved), cancellationToken);
            if (claimed == 1)
            {
                return copyId;
            }
        }

        return null;
    }
}