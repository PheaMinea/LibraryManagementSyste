namespace LibraryManagementSystem.Services;

public interface IBorrowingService
{
    Task<int> BorrowAsync(int memberId, IReadOnlyCollection<int> bookCopyIds, string? processedByUserId, CancellationToken cancellationToken = default);
    Task ReturnAsync(IReadOnlyCollection<int> borrowingDetailIds, CancellationToken cancellationToken = default);
    Task<int> ReserveAsync(int memberId, int bookId, CancellationToken cancellationToken = default);
    Task ApproveReservationAsync(int reservationId, CancellationToken cancellationToken = default);
    Task RejectReservationAsync(int reservationId, CancellationToken cancellationToken = default);
    Task CancelReservationAsync(int reservationId, int memberId, CancellationToken cancellationToken = default);
    Task RecordFinePaymentAsync(int fineId, decimal amount, string? reference, string? receivedByUserId, CancellationToken cancellationToken = default);
}