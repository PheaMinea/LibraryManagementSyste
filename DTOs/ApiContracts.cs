namespace LibraryManagementSystem.DTOs;

public sealed record ApiResponse<T>(bool Success, T? Data, string? Message = null);

public sealed record PageMetadata(int Page, int PageSize, int TotalItems, int TotalPages);

public sealed record PagedApiResponse<T>(bool Success, IReadOnlyList<T> Data, PageMetadata Pagination);

public sealed record BookDto(
    int Id,
    string Isbn,
    string Title,
    string? Description,
    string? Publisher,
    int? PublicationYear,
    string? CoverImagePath,
    int CategoryId,
    string CategoryName,
    IReadOnlyList<string> Authors,
    int TotalCopies,
    int AvailableCopies);

public sealed record CategoryDto(int Id, string Name, string? Description, int BookCount);

public sealed record AuthorDto(int Id, string FullName, string? Biography, int BookCount);

public sealed record DashboardSummaryDto(
    int TotalTitles,
    int TotalCopies,
    int AvailableCopies,
    int BorrowedCopies,
    int TotalMembers,
    int ActiveMembers,
    int OverdueBooks,
    decimal OutstandingFines);