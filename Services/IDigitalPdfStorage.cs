using Microsoft.AspNetCore.Http;

namespace LibraryManagementSystem.Services;

public interface IDigitalPdfStorage
{
    Task<DigitalPdfSaveResult> SaveAsync(IFormFile? file, CancellationToken cancellationToken);
    bool Exists(string? fileName);
    FileStream? OpenRead(string? fileName);
    Task DeleteAsync(string? fileName, CancellationToken cancellationToken);
}

public sealed record DigitalPdfSaveResult(string? FileName, long FileSizeBytes, string? ErrorKey)
{
    public bool Succeeded => FileName is not null;
}
