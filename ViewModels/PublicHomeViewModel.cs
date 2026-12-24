namespace LibraryManagementSystem.ViewModels;

public sealed class PublicHomeViewModel
{
    public IReadOnlyList<PublicHomeCategoryViewModel> Categories { get; init; } = [];
    public IReadOnlyList<PublicFeaturedBookViewModel> FeaturedBooks { get; init; } = [];
}

public sealed record PublicHomeCategoryViewModel(
    int Id,
    string Name,
    string? Description,
    int BookCount,
    string Icon);

public sealed record PublicFeaturedBookViewModel(
    int Id,
    string Title,
    string? CoverImagePath,
    string CategoryName,
    string AuthorNames,
    int? PublicationYear);