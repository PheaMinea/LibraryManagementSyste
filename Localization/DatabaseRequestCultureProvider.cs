using LibraryManagementSystem.Services;
using Microsoft.AspNetCore.Localization;

namespace LibraryManagementSystem.Localization;

public sealed class DatabaseRequestCultureProvider : RequestCultureProvider
{
    public override async Task<ProviderCultureResult?> DetermineProviderCultureResult(HttpContext httpContext)
    {
        var settings = await httpContext.RequestServices
            .GetRequiredService<ISystemSettingsService>()
            .GetLibrarySettingsAsync(httpContext.RequestAborted);

        var culture = string.Equals(settings.DefaultLanguage, "km", StringComparison.OrdinalIgnoreCase)
            ? "km"
            : "en";

        return new ProviderCultureResult(culture, culture);
    }
}