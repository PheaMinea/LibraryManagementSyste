using System.Globalization;
using LibraryManagementSystem.Data;
using LibraryManagementSystem.Models;
using Microsoft.EntityFrameworkCore;

namespace LibraryManagementSystem.Startup;

public static class LibrarySampleDataSeeder
{
    private const int SampleCount = 20;
    private const string SeedAnchorKey = "SampleDataSeedAnchorUtc";
    private const string FineSeedMarker = "Sample data v1:";

    private static readonly (string Name, string Description)[] CategorySeeds =
    [
        ("Classic Literature", "Enduring literary works from earlier periods."),
        ("Literary Fiction", "Character-focused fiction with literary themes."),
        ("Science Fiction", "Speculative fiction exploring science and society."),
        ("Romance", "Stories centered on relationships and romance."),
        ("Fantasy", "Fiction featuring imagined worlds and fantastical elements."),
        ("Contemporary Fiction", "Modern fiction set in recognizable contemporary life."),
        ("Epic Poetry", "Long-form narrative poetry and classical epics."),
        ("Software Craft", "Practical guidance on writing maintainable software."),
        ("Java Programming", "Programming references and techniques for Java."),
        ("Data Engineering", "Systems and practices for data-intensive applications."),
        ("Software Design", "Patterns and principles for designing software."),
        ("Object-Oriented Design", "Foundational object-oriented design methods."),
        ("Domain Modeling", "Modeling complex business domains in software."),
        ("Software Development", "Practical methods for professional software teams."),
        ("C Programming", "Programming references for the C language."),
        ("Algorithms", "Algorithm design, analysis, and implementation."),
        ("Historical Fiction", "Fiction set against historical events and settings."),
        ("Post-Apocalyptic Fiction", "Fiction about societies after major disasters."),
        ("Literary Adventure", "Literary novels with journeys and broad social themes."),
        ("Self-Development", "Evidence-informed habits and personal growth." )
    ];

    private static readonly (string Name, string Biography)[] AuthorSeeds =
    [
        ("F. Scott Fitzgerald", "American novelist known for portraying the Jazz Age."),
        ("Harper Lee", "American novelist whose work examines justice and community."),
        ("George Orwell", "English novelist and essayist known for political fiction."),
        ("Jane Austen", "English novelist noted for social commentary and wit."),
        ("J. R. R. Tolkien", "English writer and scholar known for high fantasy."),
        ("Paulo Coelho", "Brazilian novelist whose works explore journeys and meaning."),
        ("Homer", "Ancient Greek poet traditionally credited with the Iliad and Odyssey."),
        ("Robert C. Martin", "Software engineer and author writing about software craftsmanship."),
        ("Joshua Bloch", "Software engineer and author focused on Java best practices."),
        ("Martin Kleppmann", "Computer scientist and author specializing in distributed systems."),
        ("Eric Freeman", "Computer science educator and co-author of software design books."),
        ("Erich Gamma", "Software engineer known for work on object-oriented design patterns."),
        ("Eric Evans", "Software designer and author on domain-driven design."),
        ("Andrew Hunt", "Software developer and co-author of practical programming books."),
        ("Brian W. Kernighan", "Computer scientist and author of influential programming texts."),
        ("Thomas H. Cormen", "Computer scientist and co-author of a widely used algorithms text."),
        ("Toni Morrison", "American novelist and Nobel laureate."),
        ("Cormac McCarthy", "American novelist known for spare, formally distinctive prose."),
        ("Khaled Hosseini", "Afghan-American novelist whose work explores family and displacement."),
        ("James Clear", "Writer focused on habits, behavior, and personal improvement.")
    ];

    private static readonly BookSeed[] BookSeeds =
    [
        new("9780743273565", "The Great Gatsby", "A portrait of ambition and society in the Jazz Age.", "Scribner", 1925, 0, 0),
        new("9780061120084", "To Kill a Mockingbird", "A coming-of-age story addressing justice and community.", "Harper Perennial Modern Classics", 1960, 1, 1),
        new("9780451524935", "Nineteen Eighty-Four", "A dystopian novel about surveillance and political power.", "Signet Classics", 1949, 2, 2),
        new("9780141439518", "Pride and Prejudice", "A comedy of manners about family, reputation, and love.", "Penguin Classics", 1813, 3, 3),
        new("9780544003415", "The Lord of the Rings", "An epic fantasy journey through Middle-earth.", "Mariner Books", 1954, 4, 4),
        new("9780062315007", "The Alchemist", "A shepherd travels in search of a personal legend.", "HarperOne", 1988, 5, 5),
        new("9780140449136", "The Odyssey", "A classical epic recounting a long journey home.", "Penguin Classics", 1996, 6, 6),
        new("9780132350884", "Clean Code", "Principles and examples for writing readable software.", "Prentice Hall", 2008, 7, 7),
        new("9780134685991", "Effective Java", "Best practices for the Java programming language.", "Addison-Wesley Professional", 2017, 8, 8),
        new("9781491950357", "Designing Data-Intensive Applications", "Architectural foundations for reliable data systems.", "O'Reilly Media", 2017, 9, 9),
        new("9780596007126", "Head First Design Patterns", "An accessible introduction to object-oriented patterns.", "O'Reilly Media", 2004, 10, 10),
        new("9780201633610", "Design Patterns", "A catalog of reusable object-oriented design patterns.", "Addison-Wesley Professional", 1994, 11, 11),
        new("9780321125217", "Domain-Driven Design", "A systematic approach to modeling complex software domains.", "Addison-Wesley Professional", 2003, 12, 12),
        new("9780201616224", "The Pragmatic Programmer", "Practical guidance for building adaptable software.", "Addison-Wesley Professional", 1999, 13, 13),
        new("9780131103627", "The C Programming Language", "A concise introduction to the C language.", "Prentice Hall", 1988, 14, 14),
        new("9780262033848", "Introduction to Algorithms", "A comprehensive reference to algorithm design and analysis.", "MIT Press", 2009, 15, 15),
        new("9781400033416", "Beloved", "A novel exploring memory, family, and the legacy of slavery.", "Vintage International", 1987, 16, 16),
        new("9780307387899", "The Road", "A father and son travel through a devastated landscape.", "Vintage", 2006, 17, 17),
        new("9781594631931", "The Kite Runner", "A novel about friendship, family, and redemption.", "Riverhead Books", 2003, 18, 18),
        new("9780735211292", "Atomic Habits", "A practical guide to building better habits over time.", "Avery", 2018, 19, 19)
    ];

    private static readonly string[] MemberNames =
    [
        "Avery Brooks", "Jordan Patel", "Morgan Chen", "Taylor Rivera", "Casey Thompson",
        "Riley Johnson", "Jamie Okafor", "Cameron Lewis", "Quinn Martin", "Drew Kim",
        "Parker Davis", "Reese Ahmed", "Alex Morgan", "Skyler Wilson", "Emerson Clark",
        "Rowan Singh", "Finley Garcia", "Sage Bennett", "Dakota Moore", "Harper Nguyen"
    ];

    private static readonly string[] SampleSettingKeys =
    [
        "LibraryName", "LibraryAddress", "BorrowingDurationDays", "MaximumBooksPerMember", "FineRatePerDay",
        "ReservationHoldDays", "MembershipTermMonths", "RenewalLimit", "RenewalPeriodDays", "FineGraceDays",
        "LostBookFineMultiplier", "DamagedBookFine", "LibraryEmail", "LibraryPhone", "LibraryWebsite",
        "DefaultLanguage", "CurrencyCode", "OpeningHours", "CatalogPageSize", SeedAnchorKey
    ];

    public static async Task<SampleSeedResult> SeedAsync(
        IServiceProvider services,
        CancellationToken cancellationToken = default)
    {
        await using var scope = services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var configuration = scope.ServiceProvider.GetRequiredService<IConfiguration>();

        var databaseName = dbContext.Database.GetDbConnection().Database;
        if (!string.Equals(databaseName, "LibraryDB", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("Sample data can only be seeded into the configured LibraryDB database.");
        }

        if (!await dbContext.Database.CanConnectAsync(cancellationToken))
        {
            throw new InvalidOperationException("Unable to connect to the configured LibraryDB database.");
        }

        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);
        var inserted = new Dictionary<string, int>(StringComparer.Ordinal);
        var anchor = await SeedSettingsAsync(dbContext, configuration, inserted, cancellationToken);
        var categories = await SeedCategoriesAsync(dbContext, inserted, cancellationToken);
        var authors = await SeedAuthorsAsync(dbContext, inserted, cancellationToken);
        var books = await SeedBooksAsync(dbContext, categories, inserted, cancellationToken);
        await SeedBookAuthorsAsync(dbContext, books, authors, inserted, cancellationToken);
        var copies = await SeedBookCopiesAsync(dbContext, books, inserted, cancellationToken);
        var members = await SeedMembersAsync(dbContext, inserted, cancellationToken);
        var removed = await RemoveDuplicateSampleRecordsAsync(dbContext, anchor, books, members, copies, cancellationToken);
        var loans = await SeedBorrowingsAsync(dbContext, anchor, members, copies, inserted, cancellationToken);
        var details = await SeedBorrowingDetailsAsync(dbContext, loans, inserted, cancellationToken);
        await SetSeedCopyStatusesAsync(dbContext, loans, details, cancellationToken);
        var fines = await SeedFinesAsync(dbContext, anchor, loans, details, configuration, inserted, cancellationToken);
        await SeedReservationsAsync(dbContext, anchor, books, members, copies, inserted, cancellationToken);
        await SeedFinePaymentsAsync(dbContext, anchor, fines, inserted, cancellationToken);
        var verified = await VerifySampleRecordCountsAsync(
            dbContext, books, authors, categories, copies, members, loans, details, fines, cancellationToken);
        var incompleteTables = verified.Where(entry => entry.Value != SampleCount)
            .Select(entry => $"{entry.Key}={entry.Value}")
            .ToArray();
        if (incompleteTables.Length > 0)
        {
            throw new InvalidOperationException($"Expected {SampleCount} sample records in each business table; verification failed for: {string.Join(", ", incompleteTables)}.");
        }

        await transaction.CommitAsync(cancellationToken);
        return new SampleSeedResult(inserted, removed, verified);
    }

    private static async Task<DateTime> SeedSettingsAsync(
        ApplicationDbContext dbContext,
        IConfiguration configuration,
        IDictionary<string, int> inserted,
        CancellationToken cancellationToken)
    {
        var existing = await dbContext.SystemSettings.ToDictionaryAsync(setting => setting.Key, cancellationToken);
        DateTime anchor;
        SystemSetting? newAnchorSetting = null;
        if (existing.TryGetValue(SeedAnchorKey, out var anchorSetting))
        {
            if (!DateTime.TryParse(anchorSetting.Value, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out anchor))
            {
                throw new InvalidOperationException($"System setting '{SeedAnchorKey}' is not a valid round-trip UTC timestamp.");
            }
        }
        else
        {
            var currentTicks = DateTime.UtcNow.Ticks;
            anchor = new DateTime(currentTicks - currentTicks % 10, DateTimeKind.Utc);
            newAnchorSetting = new SystemSetting
            {
                Key = SeedAnchorKey,
                Value = anchor.ToString("O", CultureInfo.InvariantCulture),
                Description = "Internal timestamp used to keep sample borrowing dates stable across seed runs."
            };
        }

        var defaults = configuration.GetSection("LibrarySettings");
        var seeds = new (string Key, string Value, string Description)[]
        {
            ("LibraryName", defaults["LibraryName"] ?? "Northstar Library", "Library display name"),
            ("LibraryAddress", defaults["LibraryAddress"] ?? "100 Maple Avenue, Portland, OR", "Library address"),
            ("BorrowingDurationDays", defaults["BorrowingDurationDays"] ?? "14", "Standard checkout duration in days"),
            ("MaximumBooksPerMember", defaults["MaximumBooksPerMember"] ?? "5", "Maximum active copies per member"),
            ("FineRatePerDay", defaults["FineRatePerDay"] ?? "0.50", "Overdue fine assessed per day"),
            ("ReservationHoldDays", "3", "Days a ready reservation is held for pickup"),
            ("MembershipTermMonths", "12", "Standard membership term in months"),
            ("RenewalLimit", "2", "Maximum renewals per borrowing"),
            ("RenewalPeriodDays", "14", "Additional days granted per renewal"),
            ("FineGraceDays", "0", "Grace days before overdue fines begin"),
            ("LostBookFineMultiplier", "1.00", "Replacement value multiplier for lost items"),
            ("DamagedBookFine", "10.00", "Standard fine for a damaged item"),
            ("LibraryEmail", "help@northstar-library.example", "General library contact email"),
            ("LibraryPhone", "+1-202-555-0140", "General library contact phone"),
            ("LibraryWebsite", "https://northstar-library.example", "Library website address"),
            ("DefaultLanguage", "English", "Default catalog language"),
            ("CurrencyCode", "USD", "Currency code used for fines and payments"),
            ("OpeningHours", "Monday-Friday, 09:00-18:00; Saturday, 10:00-16:00", "Standard public opening hours"),
            ("CatalogPageSize", "25", "Default number of catalog results per page")
        };

        var added = 0;
        foreach (var seed in seeds)
        {
            if (existing.ContainsKey(seed.Key))
            {
                continue;
            }

            dbContext.SystemSettings.Add(new SystemSetting
            {
                Key = seed.Key,
                Value = seed.Value,
                Description = seed.Description
            });
            added++;
        }

        if (newAnchorSetting is not null)
        {
            dbContext.SystemSettings.Add(newAnchorSetting);
            added++;
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        var storedKeys = await dbContext.SystemSettings
            .Where(setting => SampleSettingKeys.Contains(setting.Key))
            .Select(setting => setting.Key)
            .ToListAsync(cancellationToken);
        var missingKeys = SampleSettingKeys.Except(storedKeys, StringComparer.OrdinalIgnoreCase).ToArray();
        if (missingKeys.Length > 0)
        {
            throw new InvalidOperationException($"Missing seeded system-setting key(s): {string.Join(", ", missingKeys)}.");
        }

        inserted[nameof(dbContext.SystemSettings)] = added;
        return anchor;
    }

    private static async Task<Dictionary<string, Category>> SeedCategoriesAsync(
        ApplicationDbContext dbContext,
        IDictionary<string, int> inserted,
        CancellationToken cancellationToken)
    {
        var existing = await dbContext.Categories.ToListAsync(cancellationToken);
        var byName = existing.GroupBy(category => category.Name, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(group => group.Key, group => group.First(), StringComparer.OrdinalIgnoreCase);
        var added = 0;
        foreach (var seed in CategorySeeds)
        {
            if (byName.ContainsKey(seed.Name))
            {
                continue;
            }

            var category = new Category { Name = seed.Name, Description = seed.Description };
            dbContext.Categories.Add(category);
            byName.Add(seed.Name, category);
            added++;
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        inserted[nameof(dbContext.Categories)] = added;
        return byName;
    }

    private static async Task<Dictionary<string, Author>> SeedAuthorsAsync(
        ApplicationDbContext dbContext,
        IDictionary<string, int> inserted,
        CancellationToken cancellationToken)
    {
        var existing = await dbContext.Authors.ToListAsync(cancellationToken);
        var byName = existing.GroupBy(author => author.FullName, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(group => group.Key, group => group.First(), StringComparer.OrdinalIgnoreCase);
        var added = 0;
        foreach (var seed in AuthorSeeds)
        {
            if (byName.ContainsKey(seed.Name))
            {
                continue;
            }

            var author = new Author { FullName = seed.Name, Biography = seed.Biography };
            dbContext.Authors.Add(author);
            byName.Add(seed.Name, author);
            added++;
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        inserted[nameof(dbContext.Authors)] = added;
        return byName;
    }

    private static async Task<Dictionary<string, Book>> SeedBooksAsync(
        ApplicationDbContext dbContext,
        IReadOnlyDictionary<string, Category> categories,
        IDictionary<string, int> inserted,
        CancellationToken cancellationToken)
    {
        var existing = await dbContext.Books.ToListAsync(cancellationToken);
        var byIsbn = existing.GroupBy(book => book.Isbn, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(group => group.Key, group => group.First(), StringComparer.OrdinalIgnoreCase);
        var added = 0;
        foreach (var seed in BookSeeds)
        {
            if (byIsbn.ContainsKey(seed.Isbn))
            {
                continue;
            }

            var category = categories[CategorySeeds[seed.CategoryIndex].Name];
            var book = new Book
            {
                Isbn = seed.Isbn,
                Title = seed.Title,
                Description = seed.Description,
                Publisher = seed.Publisher,
                PublicationYear = seed.PublicationYear,
                CategoryId = category.Id
            };
            dbContext.Books.Add(book);
            byIsbn.Add(seed.Isbn, book);
            added++;
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        inserted[nameof(dbContext.Books)] = added;
        return byIsbn;
    }

    private static async Task SeedBookAuthorsAsync(
        ApplicationDbContext dbContext,
        IReadOnlyDictionary<string, Book> books,
        IReadOnlyDictionary<string, Author> authors,
        IDictionary<string, int> inserted,
        CancellationToken cancellationToken)
    {
        var existing = await dbContext.BookAuthors.ToListAsync(cancellationToken);
        var links = existing.Select(link => (link.BookId, link.AuthorId)).ToHashSet();
        var added = 0;
        foreach (var seed in BookSeeds)
        {
            var book = books[seed.Isbn];
            var author = authors[AuthorSeeds[seed.AuthorIndex].Name];
            if (!links.Add((book.Id, author.Id)))
            {
                continue;
            }

            dbContext.BookAuthors.Add(new BookAuthor { BookId = book.Id, AuthorId = author.Id });
            added++;
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        inserted[nameof(dbContext.BookAuthors)] = added;
    }

    private static async Task<Dictionary<string, BookCopy>> SeedBookCopiesAsync(
        ApplicationDbContext dbContext,
        IReadOnlyDictionary<string, Book> books,
        IDictionary<string, int> inserted,
        CancellationToken cancellationToken)
    {
        var existing = await dbContext.BookCopies.ToListAsync(cancellationToken);
        var byCode = existing.GroupBy(copy => copy.CopyCode, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(group => group.Key, group => group.First(), StringComparer.OrdinalIgnoreCase);
        var added = 0;
        for (var index = 0; index < SampleCount; index++)
        {
            var copyCode = CopyCode(index);
            if (byCode.ContainsKey(copyCode))
            {
                continue;
            }

            var copy = new BookCopy
            {
                BookId = books[BookSeeds[index].Isbn].Id,
                CopyCode = copyCode,
                Status = CopyStatus.Available
            };
            dbContext.BookCopies.Add(copy);
            byCode.Add(copyCode, copy);
            added++;
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        inserted[nameof(dbContext.BookCopies)] = added;
        return byCode;
    }

    private static async Task<Dictionary<string, Member>> SeedMembersAsync(
        ApplicationDbContext dbContext,
        IDictionary<string, int> inserted,
        CancellationToken cancellationToken)
    {
        var existing = await dbContext.Members.ToListAsync(cancellationToken);
        var byNumber = existing.GroupBy(member => member.MemberNumber, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(group => group.Key, group => group.First(), StringComparer.OrdinalIgnoreCase);
        var added = 0;
        for (var index = 0; index < SampleCount; index++)
        {
            var memberNumber = MemberNumber(index);
            if (byNumber.ContainsKey(memberNumber))
            {
                continue;
            }

            var member = new Member
            {
                MemberNumber = memberNumber,
                FullName = MemberNames[index],
                Email = $"reader{index + 1:00}@example.org",
                PhoneNumber = $"+1-202-555-{100 + index:0000}",
                Address = $"{100 + index} Maple Avenue, Portland, OR",
                JoinedAtUtc = DateTime.UtcNow.AddDays(-365 - index * 7),
                IsActive = true,
                BorrowingLimit = 5
            };
            dbContext.Members.Add(member);
            byNumber.Add(memberNumber, member);
            added++;
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        inserted[nameof(dbContext.Members)] = added;
        return byNumber;
    }

    private static async Task<Dictionary<string, int>> RemoveDuplicateSampleRecordsAsync(
        ApplicationDbContext dbContext,
        DateTime anchor,
        IReadOnlyDictionary<string, Book> books,
        IReadOnlyDictionary<string, Member> members,
        IReadOnlyDictionary<string, BookCopy> copies,
        CancellationToken cancellationToken)
    {
        var removed = new Dictionary<string, int>(StringComparer.Ordinal);
        var copyIds = Enumerable.Range(0, SampleCount).Select(index => copies[CopyCode(index)].Id).ToArray();
        var memberIds = Enumerable.Range(0, SampleCount).Select(index => members[MemberNumber(index)].Id).ToArray();
        var details = await dbContext.BorrowingDetails
            .Where(detail => copyIds.Contains(detail.BookCopyId))
            .Include(detail => detail.Borrowing)
            .OrderBy(detail => detail.Id)
            .ToListAsync(cancellationToken);
        var detailIds = details.Select(detail => detail.Id).ToArray();
        var finesByDetail = await dbContext.Fines.Where(fine => detailIds.Contains(fine.BorrowingDetailId))
            .ToDictionaryAsync(fine => fine.BorrowingDetailId, cancellationToken);
        var fineIds = finesByDetail.Values.Select(fine => fine.Id).ToArray();
        var paidFineIds = await dbContext.FinePayments.Where(payment => fineIds.Contains(payment.FineId))
            .Select(payment => payment.FineId)
            .Distinct()
            .ToHashSetAsync(cancellationToken);
        var borrowingIds = details.Select(detail => detail.BorrowingId).Distinct().ToArray();
        var detailsPerBorrowing = await dbContext.BorrowingDetails.Where(detail => borrowingIds.Contains(detail.BorrowingId))
            .GroupBy(detail => detail.BorrowingId)
            .Select(group => new { BorrowingId = group.Key, Count = group.Count() })
            .ToDictionaryAsync(group => group.BorrowingId, group => group.Count, cancellationToken);

        var duplicateDetailsRemoved = 0;
        var duplicateFinesRemoved = 0;
        var duplicateBorrowingsRemoved = 0;
        for (var index = 0; index < SampleCount; index++)
        {
            var member = members[MemberNumber(index)];
            var copy = copies[CopyCode(index)];
            var borrowedAt = anchor.AddDays(-25 - index).AddHours(9);
            var dueAt = borrowedAt.AddDays(14);
            var active = index < 10;
            DateTime? returnedAt = active ? null : dueAt.AddDays(ReturnedLateDays(index)).AddHours(15);
            var expectedStatus = active ? BorrowingStatus.Active : BorrowingStatus.Returned;
            var candidates = details.Where(detail =>
                    detail.BookCopyId == copy.Id && detail.Borrowing.MemberId == member.Id &&
                    detail.Borrowing.Status == expectedStatus &&
                    IsWithinOneDay(detail.Borrowing.BorrowedAtUtc, borrowedAt) &&
                    IsWithinOneDay(detail.Borrowing.DueAtUtc, dueAt) &&
                    (detail.ReturnedAtUtc is null) == (returnedAt is null) &&
                    (returnedAt is null || IsWithinOneDay(detail.ReturnedAtUtc!.Value, returnedAt.Value)))
                .ToList();

            foreach (var duplicate in candidates.Skip(1))
            {
                if (!finesByDetail.TryGetValue(duplicate.Id, out var fine) ||
                    fine.Notes?.StartsWith(FineSeedMarker, StringComparison.Ordinal) != true ||
                    paidFineIds.Contains(fine.Id) ||
                    !detailsPerBorrowing.TryGetValue(duplicate.BorrowingId, out var detailCount) || detailCount != 1)
                {
                    continue;
                }

                dbContext.Fines.Remove(fine);
                dbContext.BorrowingDetails.Remove(duplicate);
                dbContext.Borrowings.Remove(duplicate.Borrowing);
                duplicateFinesRemoved++;
                duplicateDetailsRemoved++;
                duplicateBorrowingsRemoved++;
            }
        }

        if (duplicateBorrowingsRemoved > 0)
        {
            removed[nameof(dbContext.BorrowingDetails)] = duplicateDetailsRemoved;
            removed[nameof(dbContext.Fines)] = duplicateFinesRemoved;
            removed[nameof(dbContext.Borrowings)] = duplicateBorrowingsRemoved;
        }

        var bookIds = Enumerable.Range(0, 10).Select(index => books[BookSeeds[index].Isbn].Id).ToArray();
        var reservations = await dbContext.Reservations
            .Where(reservation => memberIds.Contains(reservation.MemberId) && bookIds.Contains(reservation.BookId))
            .OrderBy(reservation => reservation.Id)
            .ToListAsync(cancellationToken);
        var duplicateReservationsRemoved = 0;
        for (var index = 0; index < SampleCount; index++)
        {
            var member = members[MemberNumber(index)];
            var book = books[BookSeeds[index % 10].Isbn];
            var expectedReservedAt = anchor.AddDays(-20 + index).AddHours(10);
            var candidates = reservations.Where(reservation =>
                    reservation.MemberId == member.Id && reservation.BookId == book.Id &&
                    reservation.Status == ReservationStatus.Waiting && reservation.BookCopyId is null &&
                    reservation.NotifiedAtUtc is null && reservation.NotificationMessage is null &&
                    IsWithinOneDay(reservation.ReservedAtUtc, expectedReservedAt))
                .ToList();

            foreach (var duplicate in candidates.Skip(1))
            {
                dbContext.Reservations.Remove(duplicate);
                duplicateReservationsRemoved++;
            }
        }

        if (duplicateReservationsRemoved > 0)
        {
            removed[nameof(dbContext.Reservations)] = duplicateReservationsRemoved;
        }

        if (removed.Count > 0)
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }

        return removed;
    }

    private static bool IsWithinOneDay(DateTime actual, DateTime expected) =>
        Math.Abs((actual - expected).TotalHours) <= 24;

    private static async Task<Dictionary<string, int>> VerifySampleRecordCountsAsync(
        ApplicationDbContext dbContext,
        IReadOnlyDictionary<string, Book> books,
        IReadOnlyDictionary<string, Author> authors,
        IReadOnlyDictionary<string, Category> categories,
        IReadOnlyDictionary<string, BookCopy> copies,
        IReadOnlyDictionary<string, Member> members,
        IReadOnlyCollection<SeedLoan> loans,
        IReadOnlyCollection<SeedDetail> details,
        IReadOnlyCollection<SeedFine> fines,
        CancellationToken cancellationToken)
    {
        var counts = new Dictionary<string, int>(StringComparer.Ordinal);
        var categoryNames = CategorySeeds.Select(seed => seed.Name).ToArray();
        var authorNames = AuthorSeeds.Select(seed => seed.Name).ToArray();
        var bookIsbns = BookSeeds.Select(seed => seed.Isbn).ToArray();
        var copyCodes = Enumerable.Range(0, SampleCount).Select(CopyCode).ToArray();
        var memberNumbers = Enumerable.Range(0, SampleCount).Select(MemberNumber).ToArray();
        var memberIds = memberNumbers.Select(number => members[number].Id).ToArray();
        var bookIds = bookIsbns.Select(isbn => books[isbn].Id).ToArray();
        var loanIds = loans.Select(loan => loan.Borrowing.Id).ToArray();
        var detailIds = details.Select(detail => detail.Detail.Id).ToArray();
        var fineIds = fines.Select(fine => fine.Fine.Id).ToArray();

        counts[nameof(dbContext.Categories)] = await dbContext.Categories
            .CountAsync(category => categoryNames.Contains(category.Name), cancellationToken);
        counts[nameof(dbContext.Authors)] = await dbContext.Authors
            .CountAsync(author => authorNames.Contains(author.FullName), cancellationToken);
        counts[nameof(dbContext.Books)] = await dbContext.Books
            .CountAsync(book => bookIsbns.Contains(book.Isbn), cancellationToken);
        counts[nameof(dbContext.BookCopies)] = await dbContext.BookCopies
            .CountAsync(copy => copyCodes.Contains(copy.CopyCode), cancellationToken);
        counts[nameof(dbContext.Members)] = await dbContext.Members
            .CountAsync(member => memberNumbers.Contains(member.MemberNumber), cancellationToken);
        counts[nameof(dbContext.Borrowings)] = await dbContext.Borrowings
            .CountAsync(borrowing => memberIds.Contains(borrowing.MemberId), cancellationToken);
        counts[nameof(dbContext.BorrowingDetails)] = await dbContext.BorrowingDetails
            .CountAsync(detail => loanIds.Contains(detail.BorrowingId), cancellationToken);
        counts[nameof(dbContext.Reservations)] = await dbContext.Reservations
            .CountAsync(reservation => memberIds.Contains(reservation.MemberId) && bookIds.Contains(reservation.BookId), cancellationToken);
        counts[nameof(dbContext.Fines)] = await dbContext.Fines
            .CountAsync(fine => detailIds.Contains(fine.BorrowingDetailId) && fine.Notes != null && fine.Notes.StartsWith(FineSeedMarker), cancellationToken);

        var expectedLinks = BookSeeds.Select(seed =>
            (BookId: books[seed.Isbn].Id, AuthorId: authors[AuthorSeeds[seed.AuthorIndex].Name].Id)).ToHashSet();
        var linkCandidates = await dbContext.BookAuthors
            .Where(link => bookIds.Contains(link.BookId))
            .Select(link => new { link.BookId, link.AuthorId })
            .ToListAsync(cancellationToken);
        counts[nameof(dbContext.BookAuthors)] = linkCandidates
            .Count(link => expectedLinks.Contains((link.BookId, link.AuthorId)));

        var expectedPaymentReferences = fines.SelectMany(fine => Enumerable.Range(0, fine.PaymentAmounts.Count)
            .Select(paymentIndex => PaymentReference(fine.Index, paymentIndex))).ToArray();
        counts[nameof(dbContext.FinePayments)] = await dbContext.FinePayments
            .CountAsync(payment => payment.Reference != null && expectedPaymentReferences.Contains(payment.Reference), cancellationToken);

        counts[nameof(dbContext.SystemSettings)] = await dbContext.SystemSettings
            .CountAsync(setting => SampleSettingKeys.Contains(setting.Key), cancellationToken);

        return counts;
    }

    private static async Task<List<SeedLoan>> SeedBorrowingsAsync(
        ApplicationDbContext dbContext,
        DateTime anchor,
        IReadOnlyDictionary<string, Member> members,
        IReadOnlyDictionary<string, BookCopy> copies,
        IDictionary<string, int> inserted,
        CancellationToken cancellationToken)
    {
        var memberIds = Enumerable.Range(0, SampleCount).Select(index => members[MemberNumber(index)].Id).ToArray();
        var copyIds = Enumerable.Range(0, SampleCount).Select(index => copies[CopyCode(index)].Id).ToArray();
        var existingDetails = await dbContext.BorrowingDetails
            .Where(detail => copyIds.Contains(detail.BookCopyId))
            .Include(detail => detail.Borrowing)
            .ToListAsync(cancellationToken);
        var existingByMemberAndCopy = existingDetails
            .Where(detail => memberIds.Contains(detail.Borrowing.MemberId))
            .GroupBy(detail => (detail.Borrowing.MemberId, detail.BookCopyId))
            .ToDictionary(group => group.Key, group => group.OrderBy(detail => detail.Id).First().Borrowing);
        var loans = new List<SeedLoan>(SampleCount);
        var added = 0;

        for (var index = 0; index < SampleCount; index++)
        {
            var member = members[MemberNumber(index)];
            var borrowedAt = anchor.AddDays(-25 - index).AddHours(9);
            var dueAt = borrowedAt.AddDays(14);
            var isActive = index < 10;
            DateTime? returnedAt = isActive ? null : dueAt.AddDays(ReturnedLateDays(index)).AddHours(15);
            var copy = copies[CopyCode(index)];
            if (!existingByMemberAndCopy.TryGetValue((member.Id, copy.Id), out var borrowing))
            {
                borrowing = new Borrowing
                {
                    MemberId = member.Id,
                    BorrowedAtUtc = borrowedAt,
                    DueAtUtc = dueAt,
                    Status = isActive ? BorrowingStatus.Active : BorrowingStatus.Returned
                };
                dbContext.Borrowings.Add(borrowing);
                added++;
            }

            loans.Add(new SeedLoan(index, borrowing, copy, returnedAt));
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        inserted[nameof(dbContext.Borrowings)] = added;
        return loans;
    }

    private static async Task<List<SeedDetail>> SeedBorrowingDetailsAsync(
        ApplicationDbContext dbContext,
        IReadOnlyCollection<SeedLoan> loans,
        IDictionary<string, int> inserted,
        CancellationToken cancellationToken)
    {
        var borrowingIds = loans.Select(loan => loan.Borrowing.Id).ToArray();
        var existing = await dbContext.BorrowingDetails.Where(detail => borrowingIds.Contains(detail.BorrowingId))
            .ToListAsync(cancellationToken);
        var byPair = existing.GroupBy(detail => (detail.BorrowingId, detail.BookCopyId))
            .ToDictionary(group => group.Key, group => group.First());
        var details = new List<SeedDetail>(SampleCount);
        var added = 0;

        foreach (var loan in loans)
        {
            var pair = (loan.Borrowing.Id, loan.Copy.Id);
            if (!byPair.TryGetValue(pair, out var detail))
            {
                detail = new BorrowingDetail
                {
                    BorrowingId = loan.Borrowing.Id,
                    BookCopyId = loan.Copy.Id,
                    ReturnedAtUtc = loan.ReturnedAtUtc
                };
                dbContext.BorrowingDetails.Add(detail);
                byPair.Add(pair, detail);
                added++;
            }

            details.Add(new SeedDetail(loan, detail));
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        inserted[nameof(dbContext.BorrowingDetails)] = added;
        return details;
    }

    private static async Task SetSeedCopyStatusesAsync(
        ApplicationDbContext dbContext,
        IReadOnlyCollection<SeedLoan> loans,
        IReadOnlyCollection<SeedDetail> details,
        CancellationToken cancellationToken)
    {
        var detailByCopyId = details.ToDictionary(detail => detail.Loan.Copy.Id);
        foreach (var loan in loans)
        {
            loan.Copy.Status = detailByCopyId[loan.Copy.Id].Detail.ReturnedAtUtc is null
                ? CopyStatus.Borrowed
                : CopyStatus.Available;
        }

        await dbContext.SaveChangesAsync(cancellationToken);
    }

    private static async Task<List<SeedFine>> SeedFinesAsync(
        ApplicationDbContext dbContext,
        DateTime anchor,
        IReadOnlyCollection<SeedLoan> loans,
        IReadOnlyCollection<SeedDetail> details,
        IConfiguration configuration,
        IDictionary<string, int> inserted,
        CancellationToken cancellationToken)
    {
        var settingRate = await dbContext.SystemSettings.Where(setting => setting.Key == "FineRatePerDay")
            .Select(setting => setting.Value).SingleOrDefaultAsync(cancellationToken);
        var fineRate = decimal.TryParse(settingRate, NumberStyles.Number, CultureInfo.InvariantCulture, out var configuredRate)
            ? configuredRate
            : configuration.GetValue<decimal?>("LibrarySettings:FineRatePerDay") ?? 0.50m;
        if (fineRate <= 0)
        {
            fineRate = 0.50m;
        }

        var detailIds = details.Select(detail => detail.Detail.Id).ToArray();
        var existing = await dbContext.Fines.Where(fine => detailIds.Contains(fine.BorrowingDetailId))
            .ToListAsync(cancellationToken);
        var byDetail = existing.ToDictionary(fine => fine.BorrowingDetailId);
        var fines = new List<SeedFine>(SampleCount);
        var added = 0;

        foreach (var seedDetail in details)
        {
            var index = seedDetail.Loan.Index;
            var lateDays = LateDays(index);
            var amount = decimal.Round(fineRate * lateDays, 2, MidpointRounding.AwayFromZero);
            var paymentAmounts = ExpectedPaymentAmounts(index, amount);
            if (!byDetail.TryGetValue(seedDetail.Detail.Id, out var fine))
            {
                fine = new Fine
                {
                    BorrowingDetailId = seedDetail.Detail.Id,
                    Amount = amount,
                    AmountPaid = paymentAmounts.Sum(),
                    AssessedAtUtc = anchor,
                    Notes = $"{FineSeedMarker} overdue by {lateDays} day(s)."
                };
                dbContext.Fines.Add(fine);
                byDetail.Add(seedDetail.Detail.Id, fine);
                added++;
            }
            else if (fine.Notes?.StartsWith(FineSeedMarker, StringComparison.Ordinal) != true)
            {
                continue;
            }

            fines.Add(new SeedFine(index, fine, paymentAmounts));
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        inserted[nameof(dbContext.Fines)] = added;
        return fines;
    }

    private static async Task SeedReservationsAsync(
        ApplicationDbContext dbContext,
        DateTime anchor,
        IReadOnlyDictionary<string, Book> books,
        IReadOnlyDictionary<string, Member> members,
        IReadOnlyDictionary<string, BookCopy> copies,
        IDictionary<string, int> inserted,
        CancellationToken cancellationToken)
    {
        var memberIds = Enumerable.Range(0, SampleCount).Select(index => members[MemberNumber(index)].Id).ToArray();
        var bookIds = Enumerable.Range(0, 10).Select(index => books[BookSeeds[index].Isbn].Id).ToArray();
        var existing = await dbContext.Reservations.Where(reservation =>
                memberIds.Contains(reservation.MemberId) && bookIds.Contains(reservation.BookId))
            .ToListAsync(cancellationToken);
        var keys = existing.Select(reservation => (reservation.MemberId, reservation.BookId))
            .ToHashSet();
        var added = 0;

        for (var index = 0; index < SampleCount; index++)
        {
            var member = members[MemberNumber(index)];
            var book = books[BookSeeds[index % 10].Isbn];
            var reservedAt = anchor.AddDays(-20 + index).AddHours(10);
            if (!keys.Add((member.Id, book.Id)))
            {
                continue;
            }

            dbContext.Reservations.Add(new Reservation
            {
                MemberId = member.Id,
                BookId = book.Id,
                BookCopyId = null,
                ReservedAtUtc = reservedAt,
                Status = ReservationStatus.Waiting,
                NotificationMessage = null
            });
            added++;
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        inserted[nameof(dbContext.Reservations)] = added;
    }

    private static async Task SeedFinePaymentsAsync(
        ApplicationDbContext dbContext,
        DateTime anchor,
        IReadOnlyCollection<SeedFine> fines,
        IDictionary<string, int> inserted,
        CancellationToken cancellationToken)
    {
        var references = fines.SelectMany(fine => Enumerable.Range(0, fine.PaymentAmounts.Count)
                .Select(paymentIndex => PaymentReference(fine.Index, paymentIndex)))
            .ToArray();
        var existing = await dbContext.FinePayments.Where(payment => payment.Reference != null && references.Contains(payment.Reference))
            .Select(payment => payment.Reference!)
            .ToListAsync(cancellationToken);
        var existingReferences = existing.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var added = 0;

        foreach (var fine in fines)
        {
            for (var paymentIndex = 0; paymentIndex < fine.PaymentAmounts.Count; paymentIndex++)
            {
                var reference = PaymentReference(fine.Index, paymentIndex);
                if (!existingReferences.Add(reference))
                {
                    continue;
                }

                dbContext.FinePayments.Add(new FinePayment
                {
                    FineId = fine.Fine.Id,
                    Amount = fine.PaymentAmounts[paymentIndex],
                    PaidAtUtc = anchor,
                    Reference = reference
                });
                added++;
            }
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        inserted[nameof(dbContext.FinePayments)] = added;
    }

    private static IReadOnlyList<decimal> ExpectedPaymentAmounts(int index, decimal fineAmount)
    {
        if (index < 10)
        {
            return [fineAmount];
        }

        if (index < 15)
        {
            var partialPayment = decimal.Round(fineAmount * 0.4m, 2, MidpointRounding.AwayFromZero);
            return [partialPayment, partialPayment];
        }

        return [];
    }

    private static int LateDays(int index) => index < 10
        ? 11 + index
        : index < 15
            ? 3 + index - 10
            : 1 + index - 15;

    private static int ReturnedLateDays(int index) => LateDays(index);

    private static string CopyCode(int index) => $"SAMPLE-COPY-{index + 1:000}";

    private static string MemberNumber(int index) => $"SAMPLE-M-{index + 1:000}";

    private static string PaymentReference(int fineIndex, int paymentIndex) =>
        $"SAMPLE-PAY-{fineIndex + 1:000}-{paymentIndex + 1}";

    private sealed record BookSeed(
        string Isbn,
        string Title,
        string Description,
        string Publisher,
        int PublicationYear,
        int CategoryIndex,
        int AuthorIndex);

    private sealed record SeedLoan(int Index, Borrowing Borrowing, BookCopy Copy, DateTime? ReturnedAtUtc);

    private sealed record SeedDetail(SeedLoan Loan, BorrowingDetail Detail);

    private sealed record SeedFine(int Index, Fine Fine, IReadOnlyList<decimal> PaymentAmounts);

    public sealed record SampleSeedResult(
        IReadOnlyDictionary<string, int> Inserted,
        IReadOnlyDictionary<string, int> RemovedDuplicates,
        IReadOnlyDictionary<string, int> VerifiedSampleCounts);
}