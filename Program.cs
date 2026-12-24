using System.Globalization;
using LibraryManagementSystem;
using LibraryManagementSystem.Data;
using LibraryManagementSystem.DTOs;
using LibraryManagementSystem.Localization;
using LibraryManagementSystem.Models;
using LibraryManagementSystem.Services;
using LibraryManagementSystem.Startup;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Localization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

var connectionString = builder.Configuration.GetConnectionString("LibraryDb")
                       ?? throw new InvalidOperationException("Connection string 'LibraryDb' is not configured.");

builder.Services.AddDbContext<ApplicationDbContext>(options => options.UseMySQL(connectionString));
builder.Services.AddIdentity<ApplicationUser, ApplicationRole>(options =>
    {
        options.User.RequireUniqueEmail = true;
        options.Password.RequiredLength = 12;
        options.Password.RequireDigit = true;
        options.Password.RequireLowercase = true;
        options.Password.RequireUppercase = true;
        options.Password.RequireNonAlphanumeric = true;
        options.Lockout.MaxFailedAccessAttempts = 5;
        options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
    })
    .AddEntityFrameworkStores<ApplicationDbContext>()
    .AddDefaultTokenProviders();
builder.Services.ConfigureApplicationCookie(options =>
{
    options.LoginPath = "/Account/Login";
    options.AccessDeniedPath = "/Account/AccessDenied";
    options.SlidingExpiration = true;
    options.Events.OnRedirectToLogin = context =>
    {
        if (context.Request.Path.StartsWithSegments("/api"))
        {
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            return Task.CompletedTask;
        }

        context.Response.Redirect(context.RedirectUri);
        return Task.CompletedTask;
    };
    options.Events.OnRedirectToAccessDenied = context =>
    {
        if (context.Request.Path.StartsWithSegments("/api"))
        {
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            return Task.CompletedTask;
        }

        context.Response.Redirect(context.RedirectUri);
        return Task.CompletedTask;
    };
});

builder.Services.Configure<LibrarySettings>(builder.Configuration.GetSection("LibrarySettings"));
builder.Services.Configure<DigitalLibraryOptions>(builder.Configuration.GetSection(DigitalLibraryOptions.SectionName));
builder.Services.AddScoped<ISystemSettingsService, SystemSettingsService>();
builder.Services.AddSingleton<IDigitalPdfStorage, DigitalPdfStorage>();
builder.Services.AddScoped<IBorrowingService, BorrowingService>();
builder.Services.AddDataProtection().SetApplicationName("LibraryManagementSystem");
builder.Services.AddHttpClient("Telegram", client => client.Timeout = TimeSpan.FromSeconds(8)).RemoveAllLoggers();
builder.Services.AddScoped<ITelegramNotificationService, TelegramNotificationService>();
builder.Services.AddHostedService<TelegramNotificationBackgroundService>();
builder.Services.AddOpenApi();
builder.Services.AddLocalization(options => options.ResourcesPath = "Resources");
builder.Services.AddControllersWithViews()
    .AddViewLocalization()
    .AddDataAnnotationsLocalization(options =>
    {
        options.DataAnnotationLocalizerProvider = (_, factory) => factory.Create(typeof(SharedResource));
    })
    .ConfigureApiBehaviorOptions(options =>
{
    options.InvalidModelStateResponseFactory = context =>
    {
        var errors = context.ModelState.Values.SelectMany(value => value.Errors)
            .Select(error => error.ErrorMessage).Where(message => !string.IsNullOrWhiteSpace(message));
        return new BadRequestObjectResult(new ApiResponse<object>(false, null, string.Join(" ", errors)));
    };
});

var app = builder.Build();

if (args.Contains("--seed-staff-account", StringComparer.OrdinalIgnoreCase))
{
    await IdentitySeeder.SeedStaffAccountAsync(app.Services, app.Configuration, app.Logger);
    return;
}

if (args.Contains("--seed-sample-data", StringComparer.OrdinalIgnoreCase))
{
    var report = await LibrarySampleDataSeeder.SeedAsync(app.Services);
    foreach (var (table, count) in report.Inserted.OrderBy(entry => entry.Key, StringComparer.Ordinal))
    {
        app.Logger.LogInformation("Inserted {RecordCount} sample record(s) into {Table}.", count, table);
    }

    foreach (var (table, count) in report.RemovedDuplicates.OrderBy(entry => entry.Key, StringComparer.Ordinal))
    {
        app.Logger.LogWarning("Removed {RecordCount} duplicate sample record(s) from {Table}.", count, table);
    }

    foreach (var (table, count) in report.VerifiedSampleCounts.OrderBy(entry => entry.Key, StringComparer.Ordinal))
    {
        app.Logger.LogInformation("Verified {RecordCount} sample record(s) in {Table}.", count, table);
    }

    return;
}

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles();

var supportedCultures = new[] { new CultureInfo("en"), new CultureInfo("km") };
var localizationOptions = new RequestLocalizationOptions
{
    DefaultRequestCulture = new RequestCulture("en"),
    SupportedCultures = supportedCultures,
    SupportedUICultures = supportedCultures
};
localizationOptions.RequestCultureProviders.Clear();
localizationOptions.RequestCultureProviders.Add(new DatabaseRequestCultureProvider());
app.UseRequestLocalization(localizationOptions);

app.UseRouting();

app.UseAuthentication();
app.UseAuthorization();

app.MapStaticAssets();
app.MapControllers();
app.MapOpenApi();

app.MapControllerRoute(
        name: "default",
        pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();

await IdentitySeeder.SeedAsync(app.Services, app.Logger);

app.Run();