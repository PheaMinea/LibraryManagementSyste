using System.Reflection;
using System.Security.Claims;
using System.Text;
using LibraryManagementSystem.Controllers;
using LibraryManagementSystem.Services;
using LibraryManagementSystem.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;

namespace DigitalLibrary.Tests;

public sealed class DigitalPdfStorageTests : IDisposable
{
    private readonly string _root = Path.Combine(AppContext.BaseDirectory, "digital-pdf-tests", Guid.NewGuid().ToString("N"));
    private readonly TestWebHostEnvironment _environment;
    private readonly DigitalPdfStorage _storage;

    public DigitalPdfStorageTests()
    {
        var webRoot = Path.Combine(_root, "wwwroot");
        Directory.CreateDirectory(webRoot);
        _environment = new TestWebHostEnvironment(_root, webRoot);
        _storage = new DigitalPdfStorage(
            _environment,
            Options.Create(new DigitalLibraryOptions { StoragePath = Path.Combine(_root, "private-pdfs") }),
            NullLogger<DigitalPdfStorage>.Instance);
    }

    [Fact]
    public async Task SavesPdfWithGeneratedNameOutsidePublicRootAndRejectsTraversal()
    {
        var bytes = Encoding.ASCII.GetBytes("%PDF-1.7\nminimal test document");
        var file = CreateFile(bytes, "book-title.pdf", "application/pdf");

        var result = await _storage.SaveAsync(file, CancellationToken.None);

        Assert.True(result.Succeeded);
        Assert.Matches("^[a-f0-9]{32}\\.pdf$", result.FileName);
        Assert.NotEqual(file.FileName, result.FileName);
        var storedPath = Path.Combine(_root, "private-pdfs", result.FileName!);
        Assert.True(File.Exists(storedPath));
        Assert.False(storedPath.StartsWith(_environment.WebRootPath + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase));
        Assert.Null(_storage.OpenRead($"..{Path.DirectorySeparatorChar}secret.pdf"));
        Assert.True(_storage.Exists(result.FileName));
        Assert.False(_storage.Exists($"..{Path.DirectorySeparatorChar}secret.pdf"));

        await using var saved = _storage.OpenRead(result.FileName);
        Assert.NotNull(saved);
        var savedBytes = new byte[bytes.Length];
        var bytesRead = await saved!.ReadAsync(savedBytes);
        Assert.Equal(bytes.Length, bytesRead);
        Assert.Equal(bytes, savedBytes);

        await _storage.DeleteAsync(result.FileName, CancellationToken.None);
        Assert.Null(_storage.OpenRead(result.FileName));
        Assert.False(_storage.Exists(result.FileName));
    }

    [Theory]
    [InlineData("wrong.txt", "application/pdf", "%PDF-1.7\ncontent")]
    [InlineData("wrong.pdf", "text/plain", "%PDF-1.7\ncontent")]
    [InlineData("fake.pdf", "application/pdf", "not a pdf document")]
    public async Task RejectsFilesThatFailExtensionMimeOrSignature(string name, string contentType, string content)
    {
        var file = CreateFile(Encoding.ASCII.GetBytes(content), name, contentType);

        var result = await _storage.SaveAsync(file, CancellationToken.None);

        Assert.False(result.Succeeded);
        Assert.Equal("DIGITAL_PDF_INVALID_TYPE", result.ErrorKey);
    }

    [Fact]
    public async Task RejectsEmptyAndOversizedFilesBeforeWriting()
    {
        var emptyFile = CreateFile([], "empty.pdf", "application/pdf");
        var oversizedFile = new FormFile(new MemoryStream(), 0, 50L * 1024 * 1024 + 1, "pdfFile", "large.pdf")
        {
            Headers = new HeaderDictionary(),
            ContentType = "application/pdf"
        };

        Assert.Equal("DIGITAL_PDF_REQUIRED", (await _storage.SaveAsync(emptyFile, CancellationToken.None)).ErrorKey);
        Assert.Equal("DIGITAL_PDF_TOO_LARGE", (await _storage.SaveAsync(oversizedFile, CancellationToken.None)).ErrorKey);
        Assert.False(Directory.Exists(Path.Combine(_root, "private-pdfs")));
    }

    [Fact]
    public void RefusesPublicWebRootAsStorageLocation()
    {
        var options = Options.Create(new DigitalLibraryOptions { StoragePath = Path.Combine(_environment.WebRootPath, "uploads") });

        Assert.Throws<InvalidOperationException>(() => new DigitalPdfStorage(
            _environment,
            options,
            NullLogger<DigitalPdfStorage>.Instance));
    }

    [Fact]
    public void ReaderAndManagementEndpointsRequireTheirIntendedRolesAndAntiforgery()
    {
        Assert.Equal("Member", typeof(DigitalLibraryController).GetCustomAttribute<AuthorizeAttribute>()?.Roles);
        Assert.Equal("Admin", typeof(DigitalBooksController).GetCustomAttribute<AuthorizeAttribute>()?.Roles);
        Assert.Null(typeof(DigitalLibraryController).GetMethod(nameof(DigitalLibraryController.Document))
            ?.GetCustomAttribute<AllowAnonymousAttribute>());
        Assert.NotNull(typeof(DigitalLibraryController).GetMethod(nameof(DigitalLibraryController.SaveProgress))
            ?.GetCustomAttribute<ValidateAntiForgeryTokenAttribute>());
        Assert.NotNull(typeof(DigitalBooksController).GetMethod(nameof(DigitalBooksController.Upload))
            ?.GetCustomAttribute<ValidateAntiForgeryTokenAttribute>());
        Assert.NotNull(typeof(DigitalBooksController).GetMethod(nameof(DigitalBooksController.Remove))
            ?.GetCustomAttribute<ValidateAntiForgeryTokenAttribute>());
    }

    [Fact]
    public async Task BookFormRejectsPdfUploadAndRemovalFromNonAdmins()
    {
        var user = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.Role, "Staff")], "test"));
        var controller = new BooksController(null!, null!, null!, NullLogger<BooksController>.Instance, null!)
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext { User = user } }
        };

        var uploadResult = await controller.Create(new BookFormViewModel
        {
            DigitalPdfFile = CreateFile(Encoding.ASCII.GetBytes("%PDF-1.7\ncontent"), "book.pdf", "application/pdf")
        }, CancellationToken.None);
        var removeResult = await controller.Edit(42, new BookFormViewModel
        {
            Id = 42,
            RemoveDigitalPdf = true
        }, CancellationToken.None);

        Assert.IsType<ForbidResult>(uploadResult);
        Assert.IsType<ForbidResult>(removeResult);
    }

    public void Dispose()
    {
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, recursive: true);
        }
    }

    private static FormFile CreateFile(byte[] bytes, string name, string contentType) => new(
        new MemoryStream(bytes),
        0,
        bytes.Length,
        "pdfFile",
        name)
    {
        Headers = new HeaderDictionary(),
        ContentType = contentType
    };

    private sealed class TestWebHostEnvironment(string contentRootPath, string webRootPath) : IWebHostEnvironment
    {
        public string ApplicationName { get; set; } = "DigitalLibrary.Tests";
        public IFileProvider WebRootFileProvider { get; set; } = new NullFileProvider();
        public string WebRootPath { get; set; } = webRootPath;
        public string EnvironmentName { get; set; } = "Testing";
        public string ContentRootPath { get; set; } = contentRootPath;
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
}