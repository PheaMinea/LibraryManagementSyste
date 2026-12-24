# Complete Library Management System Audit

**Audit date:** 2026-12-18  
**Scope:** Existing ASP.NET Core MVC / .NET 10 / EF Core / MySQL application. Source and live schema were reviewed read-only. No application logic, database records, schema, or migration history was changed.

## Executive summary

The audit reviewed 59 MVC presentation/ViewModel types (58 under `ViewModels\` plus `Models\ErrorViewModel`), 15 EF-mapped entity types (including ASP.NET Identity and the `BookAuthor` join entity), all 34 live MySQL tables and their 215 columns, 34 foreign-key constraints, and 81 indexes. Two EF migrations are applied; the existing `TelegramNotificationOutbox` migration is not applied, so the current live database lacks the table and all nine of its columns.

No mapped EF column type/length/nullability mismatch or orphan data was found in the checked paths. The most important risks are the unapplied outbox migration, copy-claim and payment concurrency paths, and incomplete notification/renewal/expiry workflows. No fixes are implemented in this audit.

## Counts and confirmed results

| Audit metric | Result |
|---|---:|
| MVC ViewModel/presentation types inspected | 59 |
| EF entity types inspected | 15 |
| Live database tables | 34 |
| Live database columns | 215 |
| Live foreign-key constraints | 34 |
| Live indexes | 81 |
| Applied EF migrations | 2 |
| Pending migration already present in source | `TelegramNotificationOutbox` |
| Confirmed missing persisted fields | 9 columns in the absent outbox table |
| Confirmed mapped EF column type mismatches | 0 |
| Checked orphan and duplicate integrity counts | 0 findings; outbox duplicate check unavailable because the table is absent |

## Priority findings

| Priority | Finding | Severity | Migration/data impact |
|---|---|---|---|
| 1 | Live database has not applied `20261218145919_TelegramNotificationOutbox`; notification queue persistence/retry cannot be relied on until the existing migration is reviewed and applied. | High | Existing additive migration; backup and environment approval required. It creates a new table and does not drop existing tables. |
| 2 | `BorrowingService.BorrowAsync` reads available copies and later writes `Borrowed` without a conditional atomic claim; concurrent transactions could create multiple active details for one copy. | High data-integrity risk | No migration strictly required for conditional claim logic; an additional uniqueness strategy may require a schema migration after data review. |
| 3 | Fine payments are balance-checked in a transaction but persisted by updating a tracked `AmountPaid`; concurrent payments can race. | Medium data-integrity risk | Likely application concurrency fix; assess ledger reconciliation before any schema change. |
| 4 | Telegram notifications cover borrow/return/member-registration/reservation-ready/overdue and a manually queued daily summary, but the service contract has no fine-notification operation. | Medium feature gap | No migration needed if using the outbox; delivery is also blocked by finding 1 until migration. |
| 5 | Renewal configuration is exposed (`BookRenewalEnabled`, `MaximumRenewalCount`) but no renewal service operation was found. Reservation `Expired` exists as a status, but no expiry date or expiration worker was found. | Medium incomplete functionality | Migration may be needed only if product requirements confirm persisted renewal/expiry data. |
| 6 | Legacy singular tables coexist with current plural EF tables and form parallel data graphs. Their records were not cross-reconciled. | High data stewardship risk | No change now. Any consolidation requires an approved backup, mapping, reconciliation, and migration/archive plan; never drop based on names alone. |

## Module status

| Module | Audit status |
|---|---|
| Authentication / Identity | Identity password hashing, unique-email setting, a 12-character password minimum and complexity policy, lockout, role seeding, and account-role checks are implemented. Runtime role membership and deployment secrets were not independently tested. |
| Books / authors / categories / copies | MVC CRUD and book-cover uploads exist; EF keys, indexes, and relationships are present. The `BookAuthor` entity source file is located under `Views\Authors` despite belonging to the `Models` namespace. The JSON book API accepts a cover path string rather than using the MVC upload validation path. |
| Members / member portal | Member registration creates/links an Identity account and member record; member-facing catalog, history, reservations, and fine views are implemented. A member can exist without an Identity link by design of the nullable relationship. |
| Borrowing / returns | Service enforces active-member and loan-limit rules, updates copy/borrowing state, assesses overdue fines on return, and promotes reservations. The regular borrowing copy claim has a concurrency risk; no renewal operation was found. |
| Reservations | Waiting/Ready/Cancelled/Fulfilled state transitions, queue promotion, admin/staff approval and member cancellation are implemented. There is no persisted expiration timestamp or periodic expiration workflow. |
| Fines / payments | Fine balance and payment history are represented; positive payment and balance limits are checked. Concurrent payment writes need stronger atomicity. No fine notification event is wired to Telegram. |
| Dashboard / reports | Dashboard and reports use aggregate/query projections; API report pagination is bounded. The member report API performs per-member loan/balance queries (N+1 pattern), a performance improvement rather than a correctness finding. |
| Library settings | Settings are persisted as key/value rows in `SystemSettings`; they are not one column per form property. The table has no update timestamp or updater identity. |
| Telegram | Admin settings, token masking/protection, test actions, outbox processing, retries, event deduplication design, overdue polling, and daily summary action exist in source. The live outbox table is missing; no fine notification operation was found. |
| Public catalog / homepage | Public catalog/home projections and search/filter/page properties are implemented. These view projections are not database entities. |

## Key relationship and schema conclusions

- The active EF graph is the plural table set; the database also has a separate legacy singular-name graph. The 34 current database FK constraints were enumerated in `Database_Audit_Report.md` and checked aggregate orphan counts were zero.
- Current book/category, book-author, book-copy, member/Identity, member/borrowing, member/reservation, borrowing/detail/copy, reservation/book/copy, fine/detail/payment relationships are mapped. Restrict behavior protects active catalog/loan references; Identity claim/login/token edges cascade; the optional member-user link is set null on user deletion.
- `Borrowings.ProcessedByUserId` and `FinePayments.ReceivedByUserId` are nullable identifier strings without an FK/navigation to `AspNetUsers`. Confirm whether these are intended durable Identity references or historical snapshots before adding constraints.
- No schema columns are justified solely by form, query, computed, or status properties. For example, passwords/confirmation fields, selected files, dropdown options, page counts, derived balances, and availability counts are not missing entity/database columns.

## Security summary

- Positive controls: Identity password hashing/policy and lockout; role authorization on MVC modules; Admin-only user/role/settings controllers; antiforgery on MVC mutation forms; server-side validation; parameterized EF queries; encrypted Telegram token storage and token-masked status; extension/signature/size/path validation for MVC book covers.
- No secrets, connection values, passwords, or bot tokens are included in these reports.
- Review points: mutation APIs rely on `[ApiController]` request semantics and cookie authentication but do not visibly use MVC antiforgery attributes; verify browser/CORS/SameSite threat assumptions before classifying as exploitable. `DataProtection` key persistence is environment-dependent and should be configured for containers/multi-instance deployments.

## Report index

- [Database schema and live-model audit](Database_Schema_Audit.md)
- [ViewModel/entity field inventory and classification](ViewModel_Entity_Comparison.md)
- [Missing fields, relationships, and verification items](Missing_Fields_and_Relationships.md)
- [Module functionality findings](Module_Functionality_Audit.md)
- [Security review](Security_Audit_Report.md)
- [Prioritized recommendations](Recommended_Improvements.md)
- [Full live table/column/FK/index inventory](Database_Audit_Report.md)

## Prioritized action plan

1. **Critical:** No Critical-severity defect was confirmed in the inspected source/schema. Keep the system read-only pending review; do not make unapproved changes.
2. **High:** Back up and review the target DB, then obtain explicit approval before applying the already-authored outbox migration. Address atomic book-copy claiming and decide on an enforceable one-active-borrow-per-copy invariant.
3. **Medium:** Make fine-payment updates concurrency-safe; either implement/explicitly defer fine Telegram notices; decide whether renewal and expiration are required and implement complete workflows only after that decision. Verify API antiforgery assumptions and persistent Data Protection key storage.
4. **Low:** Reconcile the legacy/current table ownership, document identifier snapshot semantics, add settings audit metadata if required, and optimize per-member reporting queries.

## Verification limits

The live database was reached for metadata and aggregate checks. The duplicate outbox event-key query was unavailable because that table is absent. No HTTP/UI scenario tests, concurrent-workflow tests, Telegram credential test, or application build was run; the issue explicitly requires a read-only audit and prohibits rebuilding. Findings about concurrent operations are source-level risks, not a reproduced production incident.