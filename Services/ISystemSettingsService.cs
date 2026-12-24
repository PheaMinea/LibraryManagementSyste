namespace LibraryManagementSystem.Services;

public interface ISystemSettingsService
{
    Task<LibrarySettings> GetLibrarySettingsAsync(CancellationToken cancellationToken = default);
    Task SaveLibrarySettingsAsync(LibrarySettings settings, CancellationToken cancellationToken = default);
    Task ResetLibrarySettingsAsync(CancellationToken cancellationToken = default);
}