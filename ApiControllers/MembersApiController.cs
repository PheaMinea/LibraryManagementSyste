using LibraryManagementSystem.Data;
using LibraryManagementSystem.DTOs;
using LibraryManagementSystem.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace LibraryManagementSystem.ApiControllers;

[ApiController]
[Route("api/members")]
[Authorize(Roles = "Admin,Librarian,Staff")]
public class MembersApiController : ControllerBase
{
    private readonly ApplicationDbContext _dbContext;

    public MembersApiController(ApplicationDbContext dbContext) => _dbContext = dbContext;

    [HttpGet]
    public async Task<ActionResult<PagedApiResponse<MemberDto>>> GetAll(
        [FromQuery] string? search, [FromQuery] bool? active, [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20, CancellationToken cancellationToken = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);
        var members = _dbContext.Members.AsNoTracking().AsQueryable();
        if (active.HasValue)
        {
            members = members.Where(member => member.IsActive == active.Value);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            members = members.Where(member => member.MemberNumber.Contains(term) || member.FullName.Contains(term) || member.Email.Contains(term));
        }

        var total = await members.CountAsync(cancellationToken);
        var rows = await ProjectMemberDtos(members.OrderBy(member => member.FullName)
                .Skip((page - 1) * pageSize).Take(pageSize))
            .ToListAsync(cancellationToken);
        return Ok(new PagedApiResponse<MemberDto>(true, rows,
            new PageMetadata(page, pageSize, total, (int)Math.Ceiling(total / (double)pageSize))));
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<ApiResponse<MemberDto>>> GetById(int id, CancellationToken cancellationToken)
    {
        var member = await ProjectMemberDtos(_dbContext.Members.AsNoTracking().Where(item => item.Id == id))
            .SingleOrDefaultAsync(cancellationToken);
        return member is null
            ? NotFound(new ApiResponse<MemberDto>(false, null, "Member not found."))
            : Ok(new ApiResponse<MemberDto>(true, member));
    }

    [HttpPost]
    public async Task<ActionResult<ApiResponse<MemberDto>>> Create(MemberInputDto input, CancellationToken cancellationToken)
    {
        var memberNumber = input.MemberNumber.Trim();
        var email = input.Email.Trim();
        if (await _dbContext.Members.AnyAsync(member => member.MemberNumber == memberNumber, cancellationToken))
        {
            return Conflict(new ApiResponse<MemberDto>(false, null, "A member with this number already exists."));
        }

        if (await _dbContext.Members.AnyAsync(member => member.Email.ToUpper() == email.ToUpperInvariant(), cancellationToken))
        {
            return Conflict(new ApiResponse<MemberDto>(false, null, "A member with this email already exists."));
        }

        var member = new Member
        {
            MemberNumber = memberNumber,
            FullName = input.FullName.Trim(),
            Email = email,
            PhoneNumber = input.PhoneNumber?.Trim(),
            Address = input.Address?.Trim(),
            BorrowingLimit = input.BorrowingLimit,
            IsActive = input.IsActive
        };
        _dbContext.Members.Add(member);
        await _dbContext.SaveChangesAsync(cancellationToken);
        return CreatedAtAction(nameof(GetById), new { id = member.Id }, new ApiResponse<MemberDto>(true, ToDto(member)));
    }

    [HttpPut("{id:int}")]
    public async Task<ActionResult<ApiResponse<MemberDto>>> Update(int id, MemberInputDto input, CancellationToken cancellationToken)
    {
        var member = await _dbContext.Members.SingleOrDefaultAsync(item => item.Id == id, cancellationToken);
        if (member is null)
        {
            return NotFound(new ApiResponse<MemberDto>(false, null, "Member not found."));
        }

        var memberNumber = input.MemberNumber.Trim();
        var email = input.Email.Trim();
        if (await _dbContext.Members.AnyAsync(item => item.Id != id && item.MemberNumber == memberNumber, cancellationToken) ||
            await _dbContext.Members.AnyAsync(item => item.Id != id && item.Email.ToUpper() == email.ToUpperInvariant(), cancellationToken))
        {
            return Conflict(new ApiResponse<MemberDto>(false, null, "A member with this number or email already exists."));
        }

        member.MemberNumber = memberNumber;
        member.FullName = input.FullName.Trim();
        member.Email = email;
        member.PhoneNumber = input.PhoneNumber?.Trim();
        member.Address = input.Address?.Trim();
        member.BorrowingLimit = input.BorrowingLimit;
        member.IsActive = input.IsActive;
        await _dbContext.SaveChangesAsync(cancellationToken);
        return Ok(new ApiResponse<MemberDto>(true, await LoadDtoAsync(id, cancellationToken)));
    }

    [HttpPatch("{id:int}/status")]
    public async Task<ActionResult<ApiResponse<MemberDto>>> SetStatus(int id, MemberStatusInputDto input, CancellationToken cancellationToken)
    {
        var member = await _dbContext.Members.SingleOrDefaultAsync(item => item.Id == id, cancellationToken);
        if (member is null)
        {
            return NotFound(new ApiResponse<MemberDto>(false, null, "Member not found."));
        }

        member.IsActive = input.IsActive;
        await _dbContext.SaveChangesAsync(cancellationToken);
        return Ok(new ApiResponse<MemberDto>(true, await LoadDtoAsync(id, cancellationToken)));
    }

    [HttpDelete("{id:int}")]
    [Authorize(Roles = "Admin,Librarian")]
    public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
    {
        var member = await _dbContext.Members.SingleOrDefaultAsync(item => item.Id == id, cancellationToken);
        if (member is null)
        {
            return NotFound(new ApiResponse<object>(false, null, "Member not found."));
        }

        if (await _dbContext.Borrowings.AnyAsync(item => item.MemberId == id, cancellationToken) ||
            await _dbContext.Reservations.AnyAsync(item => item.MemberId == id, cancellationToken))
        {
            return Conflict(new ApiResponse<object>(false, null, "Members with borrowing or reservation history cannot be deleted; deactivate the member instead."));
        }

        _dbContext.Members.Remove(member);
        await _dbContext.SaveChangesAsync(cancellationToken);
        return NoContent();
    }

    private async Task<MemberDto?> LoadDtoAsync(int id, CancellationToken cancellationToken)
    {
        return await ProjectMemberDtos(_dbContext.Members.AsNoTracking().Where(item => item.Id == id))
            .SingleOrDefaultAsync(cancellationToken);
    }

    private static IQueryable<MemberDto> ProjectMemberDtos(IQueryable<Member> members) => members.Select(member =>
        new MemberDto(member.Id, member.MemberNumber, member.FullName, member.Email, member.PhoneNumber, member.Address,
            member.JoinedAtUtc, member.IsActive, member.BorrowingLimit,
            member.Borrowings.SelectMany(borrowing => borrowing.Details)
                .Count(detail => detail.ReturnedAtUtc == null)));

    private static MemberDto ToDto(Member member) => new(
        member.Id, member.MemberNumber, member.FullName, member.Email, member.PhoneNumber, member.Address,
        member.JoinedAtUtc, member.IsActive, member.BorrowingLimit, 0);
}
