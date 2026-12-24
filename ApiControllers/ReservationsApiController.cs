using LibraryManagementSystem.Data;
using LibraryManagementSystem.DTOs;
using LibraryManagementSystem.Models;
using LibraryManagementSystem.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace LibraryManagementSystem.ApiControllers;

[ApiController]
[Route("api/reservations")]
[Authorize(Roles = "Admin,Librarian,Staff")]
public class ReservationsApiController : ControllerBase
{
    private readonly ApplicationDbContext _dbContext;
    private readonly IBorrowingService _borrowingService;

    public ReservationsApiController(ApplicationDbContext dbContext, IBorrowingService borrowingService)
    {
        _dbContext = dbContext;
        _borrowingService = borrowingService;
    }

    [HttpGet]
    public async Task<ActionResult<PagedApiResponse<ReservationDto>>> GetAll(
        [FromQuery] string? search, [FromQuery] string? status, [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20, CancellationToken cancellationToken = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);
        var reservations = _dbContext.Reservations.AsNoTracking().Include(item => item.Member).Include(item => item.Book).AsQueryable();
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            reservations = reservations.Where(item => item.Member.FullName.Contains(term) || item.Member.MemberNumber.Contains(term) || item.Book.Title.Contains(term));
        }

        if (!string.IsNullOrWhiteSpace(status))
        {
            if (!Enum.TryParse<ReservationStatus>(status, true, out var parsedStatus) || !Enum.IsDefined(parsedStatus))
            {
                return BadRequest(new ApiResponse<object>(false, null, "Unsupported reservation status."));
            }

            reservations = reservations.Where(item => item.Status == parsedStatus);
        }

        var total = await reservations.CountAsync(cancellationToken);
        var rows = await reservations.OrderByDescending(item => item.ReservedAtUtc).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(cancellationToken);
        return Ok(new PagedApiResponse<ReservationDto>(true, rows.Select(ToDto).ToList(),
            new PageMetadata(page, pageSize, total, (int)Math.Ceiling(total / (double)pageSize))));
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<ApiResponse<ReservationDto>>> GetById(int id, CancellationToken cancellationToken)
    {
        var reservation = await LoadAsync(id, cancellationToken);
        return reservation is null
            ? NotFound(new ApiResponse<ReservationDto>(false, null, "Reservation not found."))
            : Ok(new ApiResponse<ReservationDto>(true, ToDto(reservation)));
    }

    [HttpPost]
    public async Task<ActionResult<ApiResponse<ReservationDto>>> Create(ReservationRequestDto input, CancellationToken cancellationToken)
    {
        try
        {
            var id = await _borrowingService.ReserveAsync(input.MemberId, input.BookId, cancellationToken);
            var reservation = await LoadAsync(id, cancellationToken);
            return CreatedAtAction(nameof(GetById), new { id }, new ApiResponse<ReservationDto>(true, ToDto(reservation!)));
        }
        catch (InvalidOperationException exception)
        {
            return Conflict(new ApiResponse<object>(false, null, exception.Message));
        }
    }

    [HttpPost("{id:int}/cancel")]
    public async Task<ActionResult<ApiResponse<ReservationDto>>> Cancel(int id, ReservationCancelDto input, CancellationToken cancellationToken)
    {
        try
        {
            await _borrowingService.CancelReservationAsync(id, input.MemberId, cancellationToken);
            var reservation = await LoadAsync(id, cancellationToken);
            return Ok(new ApiResponse<ReservationDto>(true, ToDto(reservation!)));
        }
        catch (InvalidOperationException exception)
        {
            return Conflict(new ApiResponse<object>(false, null, exception.Message));
        }
    }

    private Task<Reservation?> LoadAsync(int id, CancellationToken cancellationToken) => _dbContext.Reservations.AsNoTracking()
        .Include(item => item.Member).Include(item => item.Book)
        .SingleOrDefaultAsync(item => item.Id == id, cancellationToken);

    private static ReservationDto ToDto(Reservation reservation) => new(
        reservation.Id, reservation.MemberId, reservation.Member.FullName, reservation.BookId, reservation.Book.Title,
        reservation.ReservedAtUtc, reservation.NotifiedAtUtc, reservation.Status, reservation.NotificationMessage);
}