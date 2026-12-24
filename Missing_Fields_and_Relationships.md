# Missing Fields and Relationships

**Classification rule:** A candidate is called missing only when source-model expectations and live schema establish a mismatch. Example fields and presentation properties are not assumed to require database columns.

## Confirmed missing persisted fields

| Table | Missing field(s) | Expected type / constraint | Evidence | Severity | Recommendation / migration / data impact |
|---|---|---|---|---|---|
| `TelegramNotificationOutbox` (table itself absent) | `Id`, `EventKey`, `Message`, `CreatedAtUtc`, `NextAttemptAtUtc`, `DeliveredAtUtc`, `SuppressedAtUtc`, `Attempts`, `LastError` | `bigint` auto-increment PK; `varchar(160)` required unique; `longtext` required; `datetime(6)` timestamps; nullable delivery/suppression times; `int`; nullable `varchar(100)` | `Models\TelegramNotificationOutbox.cs`, `Data\ApplicationDbContext.cs`, model snapshot, and migration `20261218145919_TelegramNotificationOutbox`; table absent from live `INFORMATION_SCHEMA` and migration history. | High | Existing additive migration is available; review/backup and apply only with approval. Creates a new table/indexes; no existing table/row alteration. |

This is the only confirmed EF-model-to-live-database missing field set. Two outbox indexes are also absent: unique `EventKey`, and non-unique `(DeliveredAtUtc, SuppressedAtUtc, NextAttemptAtUtc)`.

## Relationship review and items needing business confirmation

| Relationship | Current evidence | Status | Recommendation | Migration / data impact |
|---|---|---|---|---|
| `Books.CategoryId → Categories.Id` | EF relationship and live FK with restrict behavior. | MATCHED | None. | None. |
| `BookAuthors.BookId → Books.Id`, `BookAuthors.AuthorId → Authors.Id` | Composite key plus two live FKs; many-to-many navigation. | MATCHED | None. Note entity source file location is unconventional (`Views\Authors\BookAuthor.cs`) but no schema mismatch. | None. |
| `BookCopies.BookId → Books.Id` | Required FK and live restrict constraint; unique copy code. | MATCHED | None. | None. |
| `Members.ApplicationUserId → AspNetUsers.Id` | Optional unique one-to-one FK, delete set-null. | MATCHED | Preserve optionality if staff-created non-login members are valid. | None. |
| `Borrowings.MemberId → Members.Id`; `BorrowingDetails.BorrowingId/BookCopyId` | Live FKs and indexes; active current graph. | MATCHED | Review active-copy concurrency separately; referential integrity alone does not enforce one active loan per copy. | Additional unique strategy may require a migration. |
| `Reservations.MemberId/BookId/BookCopyId` | Live FKs; optional assigned copy and queue index. | MATCHED | No FK gap. Confirm reservation expiry requirements separately; no expiry column/workflow exists. | Migration only if expiry is approved. |
| `Fines.BorrowingDetailId → BorrowingDetails.Id` | Unique FK, ensuring at most one fine per borrowing detail. | MATCHED | None. | None. |
| `FinePayments.FineId → Fines.Id` | Required FK and index. | MATCHED | Payment concurrency risk is application logic, not a missing relationship. | No migration necessarily. |
| `Borrowings.ProcessedByUserId → AspNetUsers.Id` | Nullable varchar ID exists, but no FK/navigation/constraint. | NEEDS VERIFICATION | Decide whether this is an Identity account reference or a historical immutable value. If a reference, validate/backfill before adding FK. | Migration if relationship is required; existing bad IDs may block it. |
| `FinePayments.ReceivedByUserId → AspNetUsers.Id` | Nullable varchar ID exists, but no FK/navigation/constraint. | NEEDS VERIFICATION | Same decision as processor ID; define behavior when users are deleted. | Migration if enforced; inspect existing values first. |
| `TelegramSettings → database` | `TelegramSettings` is a configuration model, not an EF entity/DbSet; bot settings use external configuration and `SystemSettings` values. | NOT A MISSING TABLE | Do not add a table just for the class. Confirm encryption/key persistence policy. | None unless design changes. |
| `Notifications` generic ledger | No entity/DbSet; Telegram outbox is a delivery queue. | NOT A MISSING TABLE | Add only if an in-app notification history is required by product scope. | Future migration if approved. |

## Candidate domain fields—not confirmed schema gaps

| Candidate | Why it is not classified as missing | Follow-up |
|---|---|---|
| Reservation approval date/by, pickup date, expiration date, rejection reason | Not present on `Reservation` or required by current workflow contract; current status and notification fields are used. | Decide if auditability/expiry is a requirement. Expiry particularly needs business logic and likely a timestamp. |
| Fine status | Fine state is represented by `Amount` versus `AmountPaid` and balance filters. | Keep derived unless a distinct workflow state is needed. |
| Payment method / generic transaction fields | `FinePayment` stores amount, paid timestamp, reference, and receiver ID; no current payment-method requirement found. | Add only for real payment-channel requirements. |
| Member account status and Identity profile | `Member.IsActive` is in current model; account locks and roles live in Identity. Legacy `member.Status` is a different unmapped schema. | Do not copy legacy columns into active entities without migration planning. |
| Book copy barcode, location, condition, acquisition date | Found in legacy `bookcopy` only, not current `BookCopy` active model. | Confirm operational need; do not call missing until approved. |
| `SystemSetting.UpdatedAt/UpdatedBy` | Current entity intentionally stores key/value/description; no update audit fields are in the active model. | Potential audit enhancement; migration and backfill policy only if required. |
| `TotalCopies`, `AvailableCopies`, `Balance`, `TotalPages`, `CanCancel`, `BookCount` | Computed/query/business state, not normalized stored columns. | Do not persist redundantly. |
| Password confirmation/current/new fields, upload files, dropdown choices, route/page filters | Form-only or UI-only values. | No schema change. |

## Live DB overview and constraint findings

- 34 tables, 215 columns, 34 FK constraints, 81 indexes; all 34 tables have primary keys.
- Current mapped table columns matched EF metadata for type/length/nullability/PK/FK presence. No confirmed incorrect data type or other existing mapped column drift.
- Aggregate orphan checks across current user/member/book/copy/borrowing/reservation/fine/payment relationships returned zero. Mapped ISBN, copy-code, and member-number duplicates were zero.
- The live database contains both singular legacy and plural current tables. Counts and record identities were not compared across these graphs; no legacy data is considered disposable.
- No outbox duplicate-key result is possible because its table is absent.
- Exact per-column schema metadata and every FK/index are in [`Database_Audit_Report.md`](Database_Audit_Report.md).

## Source-level integrity risks (not missing fields)

1. `BorrowingService.BorrowAsync` does not use a conditional compare-and-set claim before assigning `BookCopy.Status = Borrowed`; the DB has no uniqueness rule for an active `BorrowingDetails.BookCopyId`. Concurrent borrowing needs a reproduction test and an atomicity strategy.
2. `RecordFinePaymentAsync` checks available balance and then updates `AmountPaid` in a transaction, but uses no concurrency token/conditional bounded update. Concurrent payments need a transaction-level integration test and a concurrency-safe update design.
3. `ReserveAsync` checks for existing active member/book reservations but there is no unique active-reservation constraint; simultaneous creates could race. Confirm whether duplicate active reservations are prohibited by product policy.

These are source-derived risks, not claims that a corrupt database row was observed. No concurrent workflow test was run.