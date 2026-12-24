using LibraryManagementSystem.DTOs;
using LibraryManagementSystem.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LibraryManagementSystem.ApiControllers;

[ApiController]
[Route("api/system-settings")]
[Authorize(Roles = "Admin")]
public class SystemSettingsApiController : ControllerBase
{
    private readonly ISystemSettingsService _settingsService;

    public SystemSettingsApiController(ISystemSettingsService settingsService) => _settingsService = settingsService;

    [HttpGet]
    public async Task<ActionResult<ApiResponse<LibrarySettingsDto>>> Get(CancellationToken cancellationToken)
    {
        var settings = await _settingsService.GetLibrarySettingsAsync(cancellationToken);
        return Ok(new ApiResponse<LibrarySettingsDto>(true, ToDto(settings)));
    }

    [HttpPut]
    public async Task<ActionResult<ApiResponse<LibrarySettingsDto>>> Update(LibrarySettingsInputDto input, CancellationToken cancellationToken)
    {
        var settings = await _settingsService.GetLibrarySettingsAsync(cancellationToken);
        settings.LibraryName = input.LibraryName.Trim();
        settings.LibraryAddress = input.LibraryAddress?.Trim() ?? string.Empty;
        settings.BorrowingDurationDays = input.BorrowingDurationDays;
        settings.MaximumBooksPerMember = input.MaximumBooksPerMember;
        settings.FineRatePerDay = input.FineRatePerDay;
        await _settingsService.SaveLibrarySettingsAsync(settings, cancellationToken);
        return Ok(new ApiResponse<LibrarySettingsDto>(true, ToDto(settings)));
    }

    private static LibrarySettingsDto ToDto(LibrarySettings settings) => new(settings.LibraryName, settings.LibraryAddress,
        settings.BorrowingDurationDays, settings.MaximumBooksPerMember, settings.FineRatePerDay);
}