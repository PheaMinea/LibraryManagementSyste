# Database Audit Report

**Audit date:** 2026-12-18  
**Application:** Library Management System, ASP.NET Core MVC / EF Core 10 / MySQL  
**Database inspected:** `librarydb` (connected using the application's configured `LibraryDb` connection; credential values intentionally omitted)  
**Method:** Read-only queries against MySQL `INFORMATION_SCHEMA`, `__EFMigrationsHistory`, aggregate integrity queries, and comparison with `ApplicationDbContext`, entity metadata, migrations, and the model snapshot. No database rows, schema, or migration state were changed.

## Part 1: Database Overview

| Metric | Live database result |
|---|---:|
| Base tables (including `__efmigrationshistory`) | 34 |
| Columns | 215 |
| Foreign-key constraints / relationships | 34 |
| Indexes (including primary and unique indexes) | 81 |
| Tables with a primary key | 34 of 34 |
| Applied EF migrations | 2 |
| Current EF model tables | 20, including Identity and `TelegramNotificationOutbox` |
| Current EF model tables absent from the database | 1: `TelegramNotificationOutbox` |

The 34 live table names are: `__efmigrationshistory`, `applicationrole`, `applicationuser`, `aspnetroleclaims`, `aspnetroles`, `aspnetuserclaims`, `aspnetuserlogins`, `aspnetuserroles`, `aspnetusers`, `aspnetusertokens`, `author`, `authors`, `book`, `bookauthor`, `bookauthors`, `bookcopies`, `bookcopy`, `books`, `borrowing`, `borrowingdetail`, `borrowingdetails`, `borrowings`, `categories`, `category`, `fine`, `finepayment`, `finepayments`, `fines`, `member`, `members`, `reservation`, `reservations`, `systemsetting`, and `systemsettings`.

The lower-case physical names are compared case-insensitively with EF's PascalCase table names. The plural application tables match the current EF model. Separate singular-name tables coexist and are not mapped by the current `ApplicationDbContext`; they look like a prior schema and must not be dropped or merged without a data-migration plan.

## Part 2: Table and Column Inventory

The entries below enumerate every live column. `NN` means `NOT NULL`; `NULL` means nullable; `PK` means primary key; `FK → table.column` gives the referenced key and delete action; `AI` means auto-increment. An omitted key/FK/default means none is declared in the inspected metadata. Column types include MySQL lengths/precision. Explicit defaults are listed where present.

| Table | Column inventory (type; nullability; key, relationship, default, and generation metadata) | EF mapping status |
|---|---|---|
| `__efmigrationshistory` | `MigrationId` `varchar(150)` NN PK; `ProductVersion` `varchar(32)` NN | EF migration infrastructure |
| `applicationrole` | `Id` `int` NN PK AI; `RoleName` `varchar(50)` NN; `Description` `varchar(255)` NULL; `CreatedAt` `datetime` NULL default `CURRENT_TIMESTAMP` | Not mapped; legacy table |
| `applicationuser` | `Id` `int` NN PK AI; `FullName` `varchar(150)` NN; `Email` `varchar(150)` NULL; `UserName` `varchar(100)` NN; `PasswordHash` `varchar(500)` NN; `RoleId` `int` NULL FK → `applicationrole.Id` (NO ACTION); `IsActive` `tinyint(1)` NULL default `1`; `CreatedAt` `datetime` NULL default `CURRENT_TIMESTAMP`; `UpdatedAt` `datetime` NULL default `CURRENT_TIMESTAMP`, on update `CURRENT_TIMESTAMP` | Not mapped; legacy identity table, separate from ASP.NET Identity |
| `aspnetroleclaims` | `Id` `int` NN PK AI; `RoleId` `varchar(255)` NN FK → `aspnetroles.Id` (CASCADE); `ClaimType` `longtext` NULL; `ClaimValue` `longtext` NULL | Matches EF / ASP.NET Identity |
| `aspnetroles` | `Id` `varchar(255)` NN PK; `Name` `varchar(256)` NULL; `NormalizedName` `varchar(256)` NULL; `ConcurrencyStamp` `longtext` NULL | Matches EF / ASP.NET Identity |
| `aspnetuserclaims` | `Id` `int` NN PK AI; `UserId` `varchar(255)` NN FK → `aspnetusers.Id` (CASCADE); `ClaimType` `longtext` NULL; `ClaimValue` `longtext` NULL | Matches EF / ASP.NET Identity |
| `aspnetuserlogins` | `LoginProvider` `varchar(255)` NN PK; `ProviderKey` `varchar(255)` NN PK; `ProviderDisplayName` `longtext` NULL; `UserId` `varchar(255)` NN FK → `aspnetusers.Id` (CASCADE) | Matches EF / ASP.NET Identity |
| `aspnetuserroles` | `UserId` `varchar(255)` NN PK, FK → `aspnetusers.Id` (CASCADE); `RoleId` `varchar(255)` NN PK, FK → `aspnetroles.Id` (CASCADE) | Matches EF / ASP.NET Identity |
| `aspnetusers` | `Id` `varchar(255)` NN PK; `DisplayName` `longtext` NULL; `UserName` `varchar(256)` NULL; `NormalizedUserName` `varchar(256)` NULL; `Email` `varchar(256)` NULL; `NormalizedEmail` `varchar(256)` NULL; `EmailConfirmed` `tinyint(1)` NN; `PasswordHash` `longtext` NULL; `SecurityStamp` `longtext` NULL; `ConcurrencyStamp` `longtext` NULL; `PhoneNumber` `longtext` NULL; `PhoneNumberConfirmed` `tinyint(1)` NN; `TwoFactorEnabled` `tinyint(1)` NN; `LockoutEnd` `datetime` NULL; `LockoutEnabled` `tinyint(1)` NN; `AccessFailedCount` `int` NN | Matches EF / ASP.NET Identity |
| `aspnetusertokens` | `UserId` `varchar(255)` NN PK, FK → `aspnetusers.Id` (CASCADE); `LoginProvider` `varchar(255)` NN PK; `Name` `varchar(255)` NN PK; `Value` `longtext` NULL | Matches EF / ASP.NET Identity |
| `author` | `Id` `int` NN PK AI; `FullName` `varchar(150)` NN; `Biography` `text` NULL; `Country` `varchar(100)` NULL; `DateOfBirth` `date` NULL; `CreatedAt` `datetime` NULL default `CURRENT_TIMESTAMP` | Not mapped; legacy table |
| `authors` | `Id` `int` NN PK AI; `FullName` `varchar(150)` NN; `Biography` `varchar(4000)` NULL | Matches EF |
| `book` | `Id` `int` NN PK AI; `ISBN` `varchar(20)` NULL; `Title` `varchar(200)` NN; `Description` `text` NULL; `CategoryId` `int` NULL FK → `category.Id` (NO ACTION); `Publisher` `varchar(150)` NULL; `PublishedDate` `date` NULL; `Language` `varchar(50)` NULL; `PageCount` `int` NULL; `CoverImage` `varchar(500)` NULL; `CreatedAt` `datetime` NULL default `CURRENT_TIMESTAMP`; `UpdatedAt` `datetime` NULL default `CURRENT_TIMESTAMP`, on update `CURRENT_TIMESTAMP` | Not mapped; legacy table |
| `bookauthor` | `Id` `int` NN PK AI; `BookId` `int` NN FK → `book.Id` (NO ACTION); `AuthorId` `int` NN FK → `author.Id` (NO ACTION) | Not mapped; legacy junction table |
| `bookauthors` | `BookId` `int` NN PK, FK → `books.Id` (CASCADE); `AuthorId` `int` NN PK, FK → `authors.Id` (RESTRICT) | Matches EF; many-to-many junction |
| `bookcopies` | `Id` `int` NN PK AI; `BookId` `int` NN FK → `books.Id` (RESTRICT); `CopyCode` `varchar(50)` NN; `Status` `int` NN | Matches EF |
| `bookcopy` | `Id` `int` NN PK AI; `BookId` `int` NN FK → `book.Id` (NO ACTION); `CopyCode` `varchar(50)` NN; `Barcode` `varchar(100)` NULL; `ShelfLocation` `varchar(100)` NULL; `Condition` `varchar(50)` NULL; `Status` `varchar(50)` NULL default `Available`; `AcquiredDate` `date` NULL; `CreatedAt` `datetime` NULL default `CURRENT_TIMESTAMP` | Not mapped; legacy table |
| `books` | `Id` `int` NN PK AI; `Isbn` `varchar(20)` NN; `Title` `varchar(200)` NN; `Description` `varchar(2000)` NULL; `Publisher` `varchar(150)` NULL; `PublicationYear` `int` NULL; `CoverImagePath` `varchar(500)` NULL; `CategoryId` `int` NN FK → `categories.Id` (RESTRICT); `CreatedAtUtc` `datetime(6)` NN | Matches EF |
| `borrowing` | `Id` `int` NN PK AI; `BorrowingCode` `varchar(50)` NN; `MemberId` `int` NN FK → `member.Id` (NO ACTION); `BorrowDate` `datetime` NULL default `CURRENT_TIMESTAMP`; `DueDate` `datetime` NN; `ReturnDate` `datetime` NULL; `Status` `varchar(50)` NULL default `Borrowed`; `IssuedBy` `int` NULL FK → `applicationuser.Id` (NO ACTION); `Notes` `text` NULL; `CreatedAt` `datetime` NULL default `CURRENT_TIMESTAMP` | Not mapped; legacy table |
| `borrowingdetail` | `Id` `int` NN PK AI; `BorrowingId` `int` NN FK → `borrowing.Id` (NO ACTION); `BookCopyId` `int` NN FK → `bookcopy.Id` (NO ACTION); `ReturnDate` `datetime` NULL; `ConditionOnReturn` `varchar(50)` NULL; `Status` `varchar(50)` NULL default `Borrowed`; `Notes` `text` NULL | Not mapped; legacy table |
| `borrowingdetails` | `Id` `int` NN PK AI; `BorrowingId` `int` NN FK → `borrowings.Id` (CASCADE); `BookCopyId` `int` NN FK → `bookcopies.Id` (RESTRICT); `ReturnedAtUtc` `datetime(6)` NULL | Matches EF |
| `borrowings` | `Id` `int` NN PK AI; `MemberId` `int` NN FK → `members.Id` (RESTRICT); `BorrowedAtUtc` `datetime(6)` NN; `DueAtUtc` `datetime(6)` NN; `Status` `int` NN; `ProcessedByUserId` `varchar(450)` NULL | Matches EF |
| `categories` | `Id` `int` NN PK AI; `Name` `varchar(100)` NN; `Description` `varchar(500)` NULL | Matches EF |
| `category` | `Id` `int` NN PK AI; `CategoryName` `varchar(100)` NN; `Description` `text` NULL; `IsActive` `tinyint(1)` NULL default `1`; `CreatedAt` `datetime` NULL default `CURRENT_TIMESTAMP`; `UpdatedAt` `datetime` NULL default `CURRENT_TIMESTAMP`, on update `CURRENT_TIMESTAMP` | Not mapped; legacy table |
| `fine` | `Id` `int` NN PK AI; `BorrowingDetailId` `int` NN FK → `borrowingdetail.Id` (NO ACTION); `MemberId` `int` NN FK → `member.Id` (NO ACTION); `FineType` `varchar(50)` NULL; `Amount` `decimal(10,2)` NN default `0.00`; `Reason` `varchar(255)` NULL; `Status` `varchar(50)` NULL default `Unpaid`; `IssuedDate` `datetime` NULL default `CURRENT_TIMESTAMP`; `Notes` `text` NULL | Not mapped; legacy table |
| `finepayment` | `Id` `int` NN PK AI; `FineId` `int` NN FK → `fine.Id` (NO ACTION); `PaymentCode` `varchar(50)` NN; `AmountPaid` `decimal(10,2)` NN default `0.00`; `PaymentDate` `datetime` NULL default `CURRENT_TIMESTAMP`; `PaymentMethod` `varchar(50)` NULL; `ReceivedBy` `int` NULL FK → `applicationuser.Id` (NO ACTION); `Notes` `text` NULL | Not mapped; legacy table |
| `finepayments` | `Id` `int` NN PK AI; `FineId` `int` NN FK → `fines.Id` (RESTRICT); `Amount` `decimal(10,2)` NN; `PaidAtUtc` `datetime(6)` NN; `Reference` `varchar(100)` NULL; `ReceivedByUserId` `varchar(450)` NULL | Matches EF |
| `fines` | `Id` `int` NN PK AI; `BorrowingDetailId` `int` NN FK → `borrowingdetails.Id` (CASCADE); `Amount` `decimal(10,2)` NN; `AmountPaid` `decimal(10,2)` NN; `AssessedAtUtc` `datetime(6)` NN; `Notes` `varchar(500)` NULL | Matches EF |
| `member` | `Id` `int` NN PK AI; `MemberCode` `varchar(50)` NN; `FullName` `varchar(150)` NN; `Gender` `varchar(20)` NULL; `DateOfBirth` `date` NULL; `Phone` `varchar(30)` NULL; `Email` `varchar(150)` NULL; `Address` `varchar(255)` NULL; `JoinDate` `date` NULL; `ExpiryDate` `date` NULL; `Status` `varchar(50)` NULL default `Active`; `CreatedAt` `datetime` NULL default `CURRENT_TIMESTAMP`; `UpdatedAt` `datetime` NULL default `CURRENT_TIMESTAMP`, on update `CURRENT_TIMESTAMP` | Not mapped; legacy table |
| `members` | `Id` `int` NN PK AI; `MemberNumber` `varchar(30)` NN; `FullName` `varchar(150)` NN; `Email` `varchar(256)` NN; `PhoneNumber` `varchar(30)` NULL; `Address` `varchar(500)` NULL; `JoinedAtUtc` `datetime(6)` NN; `IsActive` `tinyint(1)` NN; `BorrowingLimit` `int` NN; `ApplicationUserId` `varchar(255)` NULL FK → `aspnetusers.Id` (SET NULL) | Matches EF |
| `reservation` | `Id` `int` NN PK AI; `ReservationCode` `varchar(50)` NN; `MemberId` `int` NN FK → `member.Id` (NO ACTION); `BookId` `int` NN FK → `book.Id` (NO ACTION); `ReservationDate` `datetime` NULL default `CURRENT_TIMESTAMP`; `ExpiryDate` `datetime` NULL; `Status` `varchar(50)` NULL default `Pending`; `QueuePosition` `int` NULL; `Notes` `text` NULL; `CreatedAt` `datetime` NULL default `CURRENT_TIMESTAMP` | Not mapped; legacy table |
| `reservations` | `Id` `int` NN PK AI; `MemberId` `int` NN FK → `members.Id` (RESTRICT); `BookId` `int` NN FK → `books.Id` (RESTRICT); `BookCopyId` `int` NULL FK → `bookcopies.Id` (RESTRICT); `ReservedAtUtc` `datetime(6)` NN; `NotifiedAtUtc` `datetime(6)` NULL; `Status` `int` NN; `NotificationMessage` `varchar(1000)` NULL | Matches EF |
| `systemsetting` | `Id` `int` NN PK AI; `SettingKey` `varchar(100)` NN; `SettingValue` `text` NULL; `Description` `varchar(255)` NULL; `UpdatedAt` `datetime` NULL default `CURRENT_TIMESTAMP`, on update `CURRENT_TIMESTAMP` | Not mapped; legacy table |
| `systemsettings` | `Key` `varchar(100)` NN PK; `Value` `varchar(1000)` NN; `Description` `varchar(300)` NULL | Matches EF |

## Part 3: Missing Fields

| Table | Missing field | Expected type / constraints | Reason |
|---|---|---|---|
| `TelegramNotificationOutbox` (table absent) | `Id` | `bigint`, NOT NULL, auto-increment primary key | Defined by current EF model and the unapplied `TelegramNotificationOutbox` migration. |
| `TelegramNotificationOutbox` | `EventKey` | `varchar(160)`, NOT NULL, unique | Outbox event deduplication key; its unique index is also absent. |
| `TelegramNotificationOutbox` | `Message` | `longtext`, NOT NULL | Queued notification payload. |
| `TelegramNotificationOutbox` | `CreatedAtUtc` | `datetime(6)`, NOT NULL | Outbox creation timestamp. |
| `TelegramNotificationOutbox` | `NextAttemptAtUtc` | `datetime(6)`, NOT NULL | Retry scheduling. |
| `TelegramNotificationOutbox` | `DeliveredAtUtc` | `datetime(6)`, NULL | Delivery state. |
| `TelegramNotificationOutbox` | `SuppressedAtUtc` | `datetime(6)`, NULL | Suppression state. |
| `TelegramNotificationOutbox` | `Attempts` | `int`, NOT NULL | Retry count. |
| `TelegramNotificationOutbox` | `LastError` | `varchar(100)`, NULL | Bounded last delivery error. |

These are the only missing persisted fields established by comparison of the live database with the current EF model. The inventory includes expected field/index differences—not recommendations inferred solely from example wishlists.

| Missing index | Expected definition | Reason |
|---|---|---|
| `IX_TelegramNotificationOutbox_EventKey` | Unique on `EventKey` | Defined in the pending migration to prevent duplicate queued events. |
| `IX_TelegramNotificationOutbox_DeliveredAtUtc_SuppressedAtUtc_NextAttemptAtUtc` | Non-unique composite on `DeliveredAtUtc`, `SuppressedAtUtc`, `NextAttemptAtUtc` | Defined in the pending migration to support selecting unsent, unsuppressed notifications due for retry. |

## Part 4: Missing Tables

| Suggested / expected table | Purpose | Related module | Audit conclusion |
|---|---|---|---|
| `TelegramNotificationOutbox` | Durable, deduplicated Telegram notification delivery and retry | Notifications | Expected by the current model and migration `20261218145919_TelegramNotificationOutbox`, but absent from the database; migration is pending. |
| `TelegramSettings` | Would represent bot configuration as a relational entity | Telegram settings | Not a missing EF table: `TelegramSettings` is a settings/configuration model and is not a `DbSet` or relational entity. Existing setting/configuration storage must be considered separately. |
| `Notifications` | General user-notification records | Notifications | Not a missing EF table: no corresponding entity/`DbSet` is in the current model. The Telegram outbox is a delivery queue, not a general notification ledger. |
| `Payments` | Generic payment records | Fine/payment | No missing table established: the application entity/table is `FinePayment` / `FinePayments`. |

## Part 5: Relationship Audit

All 34 live foreign-key constraints and delete actions are listed below. All live tables have primary keys. MySQL enforces these foreign keys, and aggregate orphan checks for the current book, member, borrowing, reservation, fine, payment, and member-account paths returned zero. These checks do not prove semantic correctness of legacy rows or duplicated values across separate old/new tables.

| FK column | Referenced column | On delete |
|---|---|---|
| `applicationuser.RoleId` | `applicationrole.Id` | NO ACTION |
| `aspnetroleclaims.RoleId` | `aspnetroles.Id` | CASCADE |
| `aspnetuserclaims.UserId` | `aspnetusers.Id` | CASCADE |
| `aspnetuserlogins.UserId` | `aspnetusers.Id` | CASCADE |
| `aspnetuserroles.RoleId` | `aspnetroles.Id` | CASCADE |
| `aspnetuserroles.UserId` | `aspnetusers.Id` | CASCADE |
| `aspnetusertokens.UserId` | `aspnetusers.Id` | CASCADE |
| `book.CategoryId` | `category.Id` | NO ACTION |
| `bookauthor.BookId` | `book.Id` | NO ACTION |
| `bookauthor.AuthorId` | `author.Id` | NO ACTION |
| `bookauthors.AuthorId` | `authors.Id` | RESTRICT |
| `bookauthors.BookId` | `books.Id` | CASCADE |
| `bookcopies.BookId` | `books.Id` | RESTRICT |
| `bookcopy.BookId` | `book.Id` | NO ACTION |
| `books.CategoryId` | `categories.Id` | RESTRICT |
| `borrowing.MemberId` | `member.Id` | NO ACTION |
| `borrowing.IssuedBy` | `applicationuser.Id` | NO ACTION |
| `borrowingdetail.BorrowingId` | `borrowing.Id` | NO ACTION |
| `borrowingdetail.BookCopyId` | `bookcopy.Id` | NO ACTION |
| `borrowingdetails.BookCopyId` | `bookcopies.Id` | RESTRICT |
| `borrowingdetails.BorrowingId` | `borrowings.Id` | CASCADE |
| `borrowings.MemberId` | `members.Id` | RESTRICT |
| `fine.BorrowingDetailId` | `borrowingdetail.Id` | NO ACTION |
| `fine.MemberId` | `member.Id` | NO ACTION |
| `finepayment.FineId` | `fine.Id` | NO ACTION |
| `finepayment.ReceivedBy` | `applicationuser.Id` | NO ACTION |
| `finepayments.FineId` | `fines.Id` | RESTRICT |
| `fines.BorrowingDetailId` | `borrowingdetails.Id` | CASCADE |
| `members.ApplicationUserId` | `aspnetusers.Id` | SET NULL |
| `reservation.MemberId` | `member.Id` | NO ACTION |
| `reservation.BookId` | `book.Id` | NO ACTION |
| `reservations.BookCopyId` | `bookcopies.Id` | RESTRICT |
| `reservations.BookId` | `books.Id` | RESTRICT |
| `reservations.MemberId` | `members.Id` | RESTRICT |

The current EF relationships are represented on the plural table set. The additional legacy relationships form a separate singular-name graph and are not connected to the active EF entities. This means the database does not have one unified `Book → BookCopies → Borrowings → Reservations → Fines → Payments` graph; it has parallel legacy and current graphs.

## Part 6: Indexes and Uniqueness

There are 81 indexes total. The following lists every non-primary index and its indexed columns; each table also has the primary key listed after the semicolon. `UQ` denotes a unique index and `IX` a non-unique index.

| Table | Non-primary indexes; primary key |
|---|---|
| `__efmigrationshistory` | —; PK(`MigrationId`) |
| `applicationrole` | —; PK(`Id`) |
| `applicationuser` | UQ(`Email`), UQ(`UserName`), IX(`RoleId`); PK(`Id`) |
| `aspnetroleclaims` | IX(`RoleId`); PK(`Id`) |
| `aspnetroles` | UQ `RoleNameIndex`(`NormalizedName`); PK(`Id`) |
| `aspnetuserclaims` | IX(`UserId`); PK(`Id`) |
| `aspnetuserlogins` | IX(`UserId`); PK(`LoginProvider`, `ProviderKey`) |
| `aspnetuserroles` | IX(`RoleId`); PK(`UserId`, `RoleId`) |
| `aspnetusers` | IX `EmailIndex`(`NormalizedEmail`), UQ `UserNameIndex`(`NormalizedUserName`); PK(`Id`) |
| `aspnetusertokens` | —; PK(`UserId`, `LoginProvider`, `Name`) |
| `author` | —; PK(`Id`) |
| `authors` | —; PK(`Id`) |
| `book` | UQ `ISBN`(`ISBN`), IX(`CategoryId`); PK(`Id`) |
| `bookauthor` | UQ(`BookId`, `AuthorId`), IX(`AuthorId`); PK(`Id`) |
| `bookauthors` | IX `IX_BookAuthors_AuthorId`(`AuthorId`); PK(`BookId`, `AuthorId`) |
| `bookcopies` | UQ `IX_BookCopies_CopyCode`(`CopyCode`), IX `IX_BookCopies_BookId`(`BookId`); PK(`Id`) |
| `bookcopy` | UQ(`Barcode`), UQ(`CopyCode`), IX(`BookId`); PK(`Id`) |
| `books` | UQ `IX_Books_Isbn`(`Isbn`), IX `IX_Books_CategoryId`(`CategoryId`); PK(`Id`) |
| `borrowing` | UQ(`BorrowingCode`), IX(`IssuedBy`), IX(`MemberId`); PK(`Id`) |
| `borrowingdetail` | IX(`BookCopyId`), IX(`BorrowingId`); PK(`Id`) |
| `borrowingdetails` | IX `IX_BorrowingDetails_BookCopyId_ReturnedAtUtc`(`BookCopyId`, `ReturnedAtUtc`), IX `IX_BorrowingDetails_BorrowingId`(`BorrowingId`); PK(`Id`) |
| `borrowings` | IX `IX_Borrowings_MemberId_Status`(`MemberId`, `Status`); PK(`Id`) |
| `categories` | —; PK(`Id`) |
| `category` | —; PK(`Id`) |
| `fine` | IX(`BorrowingDetailId`), IX(`MemberId`); PK(`Id`) |
| `finepayment` | UQ(`PaymentCode`), IX(`FineId`), IX(`ReceivedBy`); PK(`Id`) |
| `finepayments` | IX `IX_FinePayments_FineId`(`FineId`); PK(`Id`) |
| `fines` | UQ `IX_Fines_BorrowingDetailId`(`BorrowingDetailId`); PK(`Id`) |
| `member` | UQ(`MemberCode`); PK(`Id`) |
| `members` | UQ `IX_Members_ApplicationUserId`(`ApplicationUserId`), UQ `IX_Members_MemberNumber`(`MemberNumber`); PK(`Id`) |
| `reservation` | UQ(`ReservationCode`), IX(`BookId`), IX(`MemberId`); PK(`Id`) |
| `reservations` | IX `IX_Reservations_BookCopyId`(`BookCopyId`), IX `IX_Reservations_BookId_Status_ReservedAtUtc`(`BookId`, `Status`, `ReservedAtUtc`), IX `IX_Reservations_MemberId`(`MemberId`); PK(`Id`) |
| `systemsetting` | UQ(`SettingKey`); PK(`Id`) |
| `systemsettings` | —; PK(`Key`) |

Unique-index duplicate checks returned zero for current `Books.Isbn`, `BookCopies.CopyCode`, and `Members.MemberNumber`. A unique index enforces those values going forward. The corresponding legacy unique indexes also exist, but no cross-table duplicate reconciliation was performed.

## Part 7: EF, Migrations, Business-Module and Consistency Findings

### Model and migration consistency

- The live database records `20261218033100_InitialMySql` and `20261218080802_MemberAccountLink`, both EF product version `10.0.16`; it does not record `20261218145919_TelegramNotificationOutbox`.
- `Data/ApplicationDbContext.cs`, `Data/Migrations/ApplicationDbContextModelSnapshot.cs`, and the third migration define the outbox table. `dotnet ef migrations has-pending-model-changes --no-build` reported no changes since the last migration, so the current model and snapshot agree; the discrepancy is that the live database has not applied the existing migration.
- Comparing actual column types, lengths, nullability, primary keys, and FK presence against the EF metadata found the existing mapped tables align with the model. The absent outbox is the sole missing model table/field set. No separate Fluent configuration classes were found; entity annotations and `ApplicationDbContext.OnModelCreating` contain the configuration.
- No application raw SQL references to the legacy singular tables were found in the C# source. The diagnostic utility used for this report was temporary and is not part of the application.

### Module coverage and candidate fields

| Module | Current mapped design and audit observation |
|---|---|
| Books | `Books` maps ISBN, title, description, cover path, category, publisher, publication year, and creation time. `TotalCopies` / `AvailableCopies` are computed `[NotMapped]` properties, not missing columns. Authors are linked through `BookAuthors`. |
| Book copies | `BookCopies` maps book, unique copy code, and integer status. Barcode, shelf/location, condition, and acquisition date appear in the unmapped legacy `bookcopy` table only. Add them to the active model only if confirmed as current business requirements. |
| Members | `Members` maps member number, name, email, optional phone/address, joined date, active flag, borrowing limit, and optional unique Identity-user link. The legacy `member` table contains different code/status/date fields and is not the active model. |
| Borrowings | `Borrowings` maps member, borrowed/due dates, integer status, and processor ID; individual copy and return time are in `BorrowingDetails`. No separate `ReturnDate` on the parent is defined in the current model. |
| Reservations | `Reservations` maps member, book, optional assigned copy, requested timestamp, status, notification timestamp/message. Approval-by/date, pickup/expiry timestamps, and rejection reason are not model properties; the current workflow uses status and notification fields. They are candidate enhancements, not proven missing schema fields. |
| Fines / payments | `Fines` link uniquely to a borrowing detail and store amount, paid amount, assessed time, and notes. `FinePayments` stores amount, paid time, reference, and receiver ID. There is no explicit status or payment-method property in the current entity model; whether status derivation is sufficient is a business-rule decision. |
| Identity / roles | ASP.NET Identity is active through `AspNetUsers`, `AspNetRoles`, claims, logins, tokens, and the user-role join. `ApplicationUser` has `DisplayName` plus Identity account fields; the separate legacy `applicationuser` / `applicationrole` tables are not mapped. |
| System settings | `SystemSettings` has string primary key, required value, and optional description. It has no updated timestamp or updated-by field in the current model. |
| Notifications | No general `Notifications` entity/table exists. `TelegramNotificationOutbox` is the current durable Telegram queue model but is not yet in the live DB. |

The examples in the request are not treated as mandatory columns where the current model/workflow does not require them. In particular, no generic `Payments`, `TelegramSettings`, or `Notifications` table should be added merely because those names appeared in the example list.

### Status representation and defaults

- Current EF enum status properties are stored as integer columns: `BookCopies.Status`, `Borrowings.Status`, and `Reservations.Status`. Their C# enum ordinals are: copy `Available=0`, `Borrowed=1`, `Reserved=2`, `Withdrawn=3`; borrowing `Active=0`, `Returned=1`; reservation `Waiting=0`, `ReadyForPickup=1`, `Fulfilled=2`, `Cancelled=3`, `Expired=4`.
- The separate legacy `bookcopy.Status`, `borrowing.Status`, `borrowingdetail.Status`, and `reservation.Status` columns use nullable `varchar(50)` and textual defaults such as `Available`, `Borrowed`, or `Pending`. This is a material inconsistency across parallel legacy/current representations, not a mismatch inside the mapped EF tables.
- The inspected EF model and migrations do not configure database `CHECK` constraints for enum ranges or nonnegative amounts/counts; unrelated server-side checks were not independently enumerated. EF-required fields have `NOT NULL`; many initial values are supplied in C# rather than by a database default. Do not impose new defaults or checks without confirming legacy data and application write paths.

### Integrity checks and limitations

| Check | Result |
|---|---:|
| Orphan member-to-Identity links | 0 |
| Orphan book-to-category links | 0 |
| Orphan copies-to-books links | 0 |
| Orphan borrowings-to-members links | 0 |
| Orphan borrowing details-to-borrowings/copies links | 0 |
| Orphan reservations-to-members/books/copies links | 0 |
| Orphan fines-to-borrowing details links | 0 |
| Orphan fine payments-to-fines links | 0 |
| Duplicate ISBN values in mapped `Books` | 0 |
| Duplicate copy codes in mapped `BookCopies` | 0 |
| Duplicate member numbers in mapped `Members` | 0 |
| Duplicate outbox event keys | Not testable: the table is absent |

The audit did not enumerate business records or compare row identity/content across the parallel legacy and current tables. There are database constraints on every listed FK and relevant unique business key; no cross-table uniqueness can be inferred from those constraints. Database user role grants, server SQL mode, charset/collation per table, and migration execution against a production deployment were outside the read-only schema comparison.

## Part 8: Recommendations

1. Back up the database and verify the target environment before applying the existing `TelegramNotificationOutbox` migration. The audit did not apply it or change the migration history.
2. Do not drop the singular legacy tables: they may hold records not copied to the plural EF tables. First establish which schema is authoritative, compare row counts/business keys and resolve data ownership, then plan an explicitly reviewed migration/archive.
3. Before expanding book-copy, reservation, payment, member-status, settings-audit, or general notification fields, confirm they are required by active workflows; the current database has no schema drift for the mapped tables beyond the pending outbox.
4. Re-run the schema audit after migration and verify three migrations are recorded, the outbox indexes are present, and notification delivery works against the migrated database.

## Files and database changes

- Created: `Database_Audit_Report.md`.
- Application code, database schema/data, and migration history were not modified by the audit.
- The temporary read-only audit utility was removed after collecting results.