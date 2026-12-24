using LibraryManagementSystem.Data;
using LibraryManagementSystem.DTOs;
using LibraryManagementSystem.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace LibraryManagementSystem.ApiControllers;

[ApiController]
[Route("api/dashboard")]
[Authorize(Roles = "Admin,Librarian,Staff")]
public class DashboardApiController : ControllerBase
{
    private readonly ApplicationDbContext _dbContext;

    public DashboardApiController(ApplicationDbContext dbContext) => _dbContext = dbContext;

    [HttpGet]
    public async Task<ActionResult<ApiResponse<DashboardSummaryDto>>> Get(CancellationToken cancellationToken)
    {
        var summary = new DashboardSummaryDto(
            await _dbContext.Books.CountAsync(cancellationToken),
            await _dbContext.BookCopies.CountAsync(cancellationToken),
            await _dbContext.BookCopies.CountAsync(copy => copy.Status == CopyStatus.Available, cancellationToken),
            await _dbContext.BookCopies.CountAsync(copy => copy.Status == CopyStatus.Borrowed, cancellationToken),
            await _dbContext.Members.CountAsync(cancellationToken),
            await _dbContext.Members.CountAsync(member => member.IsActive, cancellationToken),
            await _dbContext.BorrowingDetails.CountAsync(detail => detail.ReturnedAtUtc == null && detail.Borrowing.DueAtUtc < DateTime.UtcNow, cancellationToken),
            await _dbContext.Fines.SumAsync(fine => (decimal?)(fine.Amount - fine.AmountPaid), cancellationToken) ?? 0m);
        return Ok(new ApiResponse<DashboardSummaryDto>(true, summary));
    }
}