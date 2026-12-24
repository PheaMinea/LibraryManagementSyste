# Recommended Improvements and Prioritized Action Plan

This is a proposal only. The audit was read-only; none of the recommendations below have been implemented. Do not apply a migration or alter data until the audit findings and plan are reviewed and approved.

## Priority 1 — High

| Action | Evidence / outcome | Migration? | Data risk / guardrail |
|---|---|---|---|
| Review, back up, and obtain approval to apply existing migration `20261218145919_TelegramNotificationOutbox` to the intended database. | Live database has only two migrations; the model/worker expects the outbox table. Validate table/index creation and end-to-end retry after migration. | Yes, existing additive migration. | It creates a new table and indexes. Confirm target DB and backup; do not drop/reset/alter existing records. |
| Make ordinary borrowing claim copies atomically. Use a compare-and-set status update or safe row locking before adding borrowing details; ensure failures roll back. Add an invariant preventing multiple active loan details per copy where supported. | Current service reads available copies then writes status without a conditional status predicate; no unique active-copy constraint. | Code change; an index/constraint may be needed after assessing historical duplicate active loans. | First inspect active data and design around returned-history rows; never delete borrowing history. |
| Add a concurrent borrowing test and prove two requests for the same final available copy result in exactly one successful borrowing. | No concurrency test was run. | No migration for test itself. | Use isolated test DB; do not mutate production DB. |

## Priority 2 — Medium

| Action | Evidence / outcome | Migration? | Data risk / guardrail |
|---|---|---|---|
| Make fine payment balance update concurrency-safe with a bounded atomic update/appropriate lock, and add concurrent-payment integration tests. | `RecordFinePaymentAsync` checks balance then updates tracked `AmountPaid`; payment rows have no conflict token. | Usually application-only; optional constraint depends on design. | Compare `SUM(FinePayments.Amount)` with `Fines.AmountPaid` before any reconciliation; preserve ledger rows. |
| Implement Telegram fine notifications or formally defer them. Queue only after fine transaction commit and tolerate Telegram failures. | Fine creation occurs in `BorrowingService.ReturnAsync`; `ITelegramNotificationService` has no fine notification method. | No new table if using outbox; outbox migration is prerequisite. | Must not block returns or duplicate notifications. |
| Decide whether book renewals are a supported feature. If yes, implement permission/state/rule checks, store a renewal count only if required, and enforce `MaximumRenewalCount`; otherwise remove/label the inactive controls. | Renewal settings exist but no `RenewAsync`/renewal workflow was found. | Possible future migration for count/history only if product requires it. | Existing loans remain unchanged; define due-date and fine semantics first. |
| Decide reservation expiration rules. If required, define expiry duration, persist expiration timestamp, and reliably transition/notify; otherwise remove `Expired` implication. | `ReservationStatus.Expired` exists but entity has no expiration timestamp and no expiry worker was found. | Likely yes if expiration date must be durable. | Backfill policy and treatment of current waiting/ready reservations must be approved. |
| Validate API CSRF model and make authentication explicit. | API mutation controllers use authorized cookie-based app but no MVC antiforgery attributes; exploitability not proven. | No schema migration. | Test actual browser/CORS/cookie behavior before changing auth. |
| Persist Data Protection keys for multi-instance/restart scenarios. | Telegram token protected via Data Protection; explicit durable key-ring provider not visible in app configuration. | Deployment configuration only. | Key loss makes protected settings undecryptable; preserve current keys and test recovery. |
| Decide if `ProcessedByUserId` and `ReceivedByUserId` are real Identity references. If so, add navigations/FKs only after auditing current values and deletion policy. | Nullable columns exist without FKs. | Yes if enforcing FKs. | Existing null/orphan identifier values may block migration; reconcile, never discard by default. |
| Reconcile legacy singular tables with plural EF tables. Identify authoritative graph, compare counts/keys/content, and produce a backed-up migration/archive plan. | Two parallel schema graphs exist; row-level equivalence was not checked. | Potentially substantial migration/archive; no immediate change. | Highest data-loss risk. Never drop or merge tables before owner approval and verified backup. |

## Priority 3 — Low

| Action | Evidence / outcome | Migration? | Data risk / guardrail |
|---|---|---|---|
| Optimize member reporting API to batch loan/balance aggregates rather than querying per member. | `ReportsApiController.Members` does per-member queries after page fetch. | No. | Keep output and authorization unchanged. |
| Consider settings update audit metadata (`UpdatedAtUtc`, `UpdatedByUserId`) if administrative traceability is required. | `SystemSettings` stores only key/value/description. | Yes if adopted. | Define update/backfill and Identity deletion behavior before adding fields. |
| Normalize entity file organization by relocating `BookAuthor` source from `Views\Authors` to a model folder in a separately reviewed refactor. | Namespace is `Models`, path is under `Views`. | No DB change expected; EF snapshot should remain unchanged. | Use migration-diff check before any later refactor; not part of this read-only audit. |
| Align API cover image handling with the validated MVC managed-upload policy. | API accepts cover path strings while MVC uses upload validation. | No. | Preserve existing external/legacy URLs unless compatibility policy says otherwise. |

## Suggested verification gates before approval

1. Confirm backup is restorable and database/environment are the intended target.
2. Verify active copies cannot be borrowed twice under concurrent requests.
3. Verify concurrent payment totals and ledger consistency.
4. Apply the outbox migration only after approval, then check migration history, both indexes, delivery success/failure retry, disabled-notifications behavior, and token decryption after restart.
5. Review role membership and test Admin/Staff/Member boundaries, MVC antiforgery, API auth/CSRF assumptions, and upload rejection.
6. Confirm product rules for renewals, reservation expiry, fine notifications, and payment receiver auditing before any schema design.

## No action taken

No application source, DB schema/data, user accounts/passwords, migrations, or legacy tables were changed. No migration was generated/applied and no build or functional test was run.