using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace LibraryManagementSystem.Services;

public sealed class DigitalPdfStorage : IDigitalPdfStorage
{
    private const string PdfContentType = "application/pdf";
    private const string PdfExtension = ".pdf";
    private const long MaximumPdfFileSizeBytes = 50 * 1024 * 1024;
    private readonly string _storageDirectory;
    private readonly ILogger<DigitalPdfStorage> _logger;

    public DigitalPdfStorage(
        IWebHostEnvironment environment,
        IOptions<DigitalLibraryOptions> options,
        ILogger<DigitalPdfStorage> logger)
    {
        var configuredPath = options.Value.StoragePath;
        _storageDirectory = Path.GetFullPath(string.IsNullOrWhiteSpace(configuredPath)
            ? Path.Combine(environment.ContentRootPath, "App_Data", "digital-books")
            : Path.IsPathRooted(configuredPath)
                ? configuredPath
                : Path.Combine(environment.ContentRootPath, configuredPath));
        _logger = logger;

        var webRoot = Path.GetFullPath(environment.WebRootPath ?? Path.Combine(environment.ContentRootPath, "wwwroot"));
        if (IsWithinDirectory(webRoot, _storageDirectory))
        {
            throw new InvalidOperationException("Digital book storage must be outside the public web root.");
        }
    }

    public async Task<DigitalPdfSaveResult> SaveAsync(IFormFile? file, CancellationToken cancellationToken)
    {
        if (file is null || file.Length == 0)
        {
            return new DigitalPdfSaveResult(null, 0, "DIGITAL_PDF_REQUIRED");
        }

        if (file.Length > MaximumPdfFileSizeBytes)
        {
            return new DigitalPdfSaveResult(null, 0, "DIGITAL_PDF_TOO_LARGE");
        }

        if (!string.Equals(Path.GetExtension(file.FileName), PdfExtension, StringComparison.OrdinalIgnoreCase) ||
            !string.Equals(file.ContentType, PdfContentType, StringComparison.OrdinalIgnoreCase))
        {
            return new DigitalPdfSaveResult(null, 0, "DIGITAL_PDF_INVALID_TYPE");
        }

        var header = new byte[5];
        await using (var input = file.OpenReadStream())
        {
            var bytesRead = await input.ReadAsync(header.AsMemory(), cancellationToken);
            if (bytesRead != header.Length || !header.AsSpan().SequenceEqual("%PDF-"u8))
            {
                return new DigitalPdfSaveResult(null, 0, "DIGITAL_PDF_INVALID_TYPE");
            }
        }

        var fileName = $"{Guid.NewGuid():N}{PdfExtension}";
        if (!TryResolvePath(fileName, out var filePath))
        {
            return new DigitalPdfSaveResult(null, 0, "DIGITAL_PDF_UPLOAD_FAILED");
        }

        try
        {
            Directory.CreateDirectory(_storageDirectory);
            await using var source = file.OpenReadStream();
            await using var destination = new FileStream(filePath, FileMode.CreateNew, FileAccess.Write, FileShare.None);
            await source.CopyToAsync(destination, cancellationToken);
            return new DigitalPdfSaveResult(fileName, file.Length, null);
        }
        catch (OperationCanceledException)
        {
            TryDeletePartialFile(filePath);
            throw;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            TryDeletePartialFile(filePath);
            _logger.LogWarning("Digital PDF upload failed during server-side file handling ({ExceptionType}).", exception.GetType().Name);
            return new DigitalPdfSaveResult(null, 0, "DIGITAL_PDF_UPLOAD_FAILED");
        }
    }

    public FileStream? OpenRead(string? fileName)
    {
        if (!TryResolvePath(fileName, out var filePath) || !File.Exists(filePath))
        {
            return null;
        }

        try
        {
            return new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete, 64 * 1024, FileOptions.Asynchronous | FileOptions.SequentialScan);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            _logger.LogWarning("Digital PDF could not be opened ({ExceptionType}).", exception.GetType().Name);
            return null;
        }
    }

    public bool Exists(string? fileName) =>
        TryResolvePath(fileName, out var filePath) && File.Exists(filePath);

    public Task DeleteAsync(string? fileName, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (TryResolvePath(fileName, out var filePath))
        {
            try
            {
                File.Delete(filePath);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                _logger.LogWarning("Digital PDF cleanup failed ({ExceptionType}).", exception.GetType().Name);
            }
        }

        return Task.CompletedTask;
    }

    private bool TryResolvePath(string? fileName, out string filePath)
    {
        filePath = string.Empty;
        if (string.IsNullOrWhiteSpace(fileName) || Path.GetFileName(fileName) != fileName ||
            !string.Equals(Path.GetExtension(fileName), PdfExtension, StringComparison.Ordinal) ||
            !Guid.TryParseExact(Path.GetFileNameWithoutExtension(fileName), "N", out _))
        {
            return false;
        }

        var fullPath = Path.GetFullPath(Path.Combine(_storageDirectory, fileName));
        if (IsWithinDirectory(_storageDirectory, fullPath) &&
            !string.Equals(fullPath, _storageDirectory, StringComparison.OrdinalIgnoreCase))
        {
            filePath = fullPath;
            return true;
        }

        return false;
    }

    private static bool IsWithinDirectory(string parentDirectory, string path)
    {
        var relativePath = Path.GetRelativePath(parentDirectory, path);
        return relativePath == "." ||
               (!Path.IsPathRooted(relativePath) && relativePath != ".." &&
                !relativePath.StartsWith($"..{Path.DirectorySeparatorChar}", StringComparison.Ordinal));
    }

    private void TryDeletePartialFile(string filePath)
    {
        try
        {
            File.Delete(filePath);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            _logger.LogWarning("A partial digital PDF could not be removed after upload failure ({ExceptionType}).", exception.GetType().Name);
        }
    }
}
