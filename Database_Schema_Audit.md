# Database Schema Audit

**Audit date:** 2026-12-18  
**Database:** `librarydb` (credential details intentionally omitted)  
**Method:** Read-only MySQL `INFORMATION_SCHEMA`, migration history, EF metadata/model snapshot, and aggregate orphan/duplicate checks. No schema or record changes were made.

## Overview

| Measure | Observed |
|---|---:|
| Base tables, including `__EFMigrationsHistory` | 34 |
| Columns | 215 |
| Foreign-key constraints | 34 |
| Indexes, including primary and unique indexes | 81 |
| Tables with primary keys | 34 / 34 |
| Applied migrations | 2 |
| EF model tables | 20 |
| EF model table missing from DB | `TelegramNotificationOutbox` |

The complete 34-table, 215-column inventory (column types/lengths, nullability, defaults, auto-increment, PK/FK/delete rules, indexes and EF mapping status) is in [`Database_Audit_Report.md`](Database_Audit_Report.md), Part 2 and Parts 5–6. This schema-specific companion captures the audit results and actionable differences without duplicating that full inventory.

## Live table inventory

`__efmigrationshistory`, `applicationrole`, `applicationuser`, `aspnetroleclaims`, `aspnetroles`, `aspnetuserclaims`, `aspnetuserlogins`, `aspnetuserroles`, `aspnetusers`, `aspnetusertokens`, `author`, `authors`, `book`, `bookauthor`, `bookauthors`, `bookcopies`, `bookcopy`, `books`, `borrowing`, `borrowingdetail`, `borrowingdetails`, `borrowings`, `categories`, `category`, `fine`, `finepayment`, `finepayments`, `fines`, `member`, `members`, `reservation`, `reservations`, `systemsetting`, `systemsettings`.

The singular legacy table set (`book`, `bookcopy`, `member`, `borrowing`, `borrowingdetail`, `fine`, `finepayment`, `reservation`, `category`, `author`, `bookauthor`, `applicationuser`, `applicationrole`, `systemsetting`) coexists with the plural active EF set. These are not treated as dropped/missing active tables: their rows and content were not cross-reconciled. No cleanup or rename is recommended without explicit data lineage and backup.

## Model, migration, and constraint comparison

- The current EF mapped tables align with their actual column type, length, nullability, PK, and FK metadata where those tables exist. No confirmed mapped-column type mismatch was found.
- The migrations recorded in the database are `20261218033100_InitialMySql` and `20261218080802_MemberAccountLink` (EF product version `10.0.16`). `20261218145919_TelegramNotificationOutbox` is present in source but absent from migration history.
- `dotnet ef migrations has-pending-model-changes --no-build` returned no pending model changes; the model snapshot agrees with the current model. This does not mean every existing migration is applied to the live database.
- The live DB has no table/columns/indexes for the outbox migration. Expected columns: `Id bigint` auto-increment PK; `EventKey varchar(160)` unique; `Message longtext`; `CreatedAtUtc datetime(6)`; `NextAttemptAtUtc datetime(6)`; nullable `DeliveredAtUtc`, `SuppressedAtUtc`; `Attempts int`; nullable `LastError varchar(100)`. The unique event-key index and due/retry composite index are also absent.
- The missing outbox table is the only confirmed missing EF model table/field set. No existing table is missing merely because an example requirement listed an optional business property.
- `Borrowings.ProcessedByUserId` and `FinePayments.ReceivedByUserId` are nullable varchar identifier columns without Identity FKs. This is a relationship design question, not a confirmed defect until the intended retention semantics are confirmed.

## Relationships and indexes

- All 34 live FK constraints and deletion rules are enumerated in `Database_Audit_Report.md`, Part 5. All 34 tables have primary keys.
- The current plural EF tables represent the active graph. Legacy singular tables form a parallel graph, rather than one connected book-copy-borrowing-reservation-fine-payment graph.
- The checked current-path orphan counts were zero for member-to-Identity, book-to-category, copy-to-book, borrowing-to-member, borrowing detail-to-borrowing/copy, reservation-to-member/book/copy, fine-to-detail, and payment-to-fine.
- The 81-index inventory is in `Database_Audit_Report.md`, Part 6. Duplicate checks found no duplicate mapped ISBNs, copy codes, or member numbers. Outbox event keys cannot be checked because the table is absent.
- EF model/migration source does not configure CHECK constraints for enum ranges or nonnegative amounts/counts; live `CHECK_CONSTRAINTS` metadata was not separately queried. Application validation exists for several paths; whether DB checks are appropriate requires compatibility review.

## Severity-ranked findings

| Severity | Finding and evidence | Recommendation | Migration required? | Existing-data effect |
|---|---|---|---|---|
| High | Outbox table and its nine columns/two indexes are absent although `ApplicationDbContext`, model snapshot, and migration define them. | Review environment and backup, then apply the existing additive migration only after owner approval. | Yes—existing migration; do not generate or apply in this audit. | Creates a new table; no existing rows/tables are dropped. |
| High | Two physically parallel legacy/current table graphs exist; no row-by-row data reconciliation was done. | Identify source of truth and compare counts/business keys before any data migration/archive. | Possible future migration, only after approval. | Potentially significant; do not delete, merge, or rewrite now. |
| Medium / verify | `Borrowings.ProcessedByUserId` and `FinePayments.ReceivedByUserId` have no FK to `AspNetUsers`. | Decide whether identifiers must reference live users or are historical snapshots; add relationships only for the former. | Yes if converted to enforced FKs. | Existing invalid identifiers could block migration; inspect and resolve first. |
| Low | `SystemSettings` has key/value/description only; no updated-at/by audit columns. | Add audit metadata only if operational requirements need it. | Yes if required. | Backfill/default policy required; no immediate data issue established. |

## Integrity check results and limitations

| Check | Result |
|---|---:|
| Checked orphan relationships | 0 |
| Duplicate ISBN in current `Books` | 0 |
| Duplicate `BookCopies.CopyCode` | 0 |
| Duplicate `Members.MemberNumber` | 0 |
| Duplicate outbox event key | Not available; table absent |

Schema metadata was read successfully. The outbox duplicate query cannot run until the table exists. Cross-table legacy/current row duplication, production DB grants, charset/collation, SQL mode, and actual migration execution were not verified. See the full inventory in `Database_Audit_Report.md` for exact table-column data.