# Security Audit Report

**Scope:** Identity, role authorization, MVC/API mutations, validation, file upload, database access, Telegram secret handling, error/logging patterns, and Razor output. Read-only review only; secrets and credential values are intentionally excluded.

## Positive controls observed

| Area | Evidence | Assessment |
|---|---|---|
| Authentication | `Program.cs` configures ASP.NET Core Identity with EF stores, unique email, 12-character minimum, digit/lowercase/uppercase/non-alphanumeric requirements, and lockout after five failures for 15 minutes. | Strong baseline. Actual deployment configuration and role assignments were not runtime-verified. |
| Password handling | Controllers use `UserManager`/`SignInManager`; User create and registration use Identity APIs. Bootstrap credentials are obtained from configuration, not hardcoded values in source. | Password hashes are Identity-managed; report contains no password/config values. Explicit bootstrap policy-bypass option should be unavailable in production. |
| Authorization | Users/Roles/SystemSettings are `[Authorize(Roles="Admin")]`; reports are restricted to Admin/Librarian; staff modules and API controllers declare staff roles; member portal requires Member. | Clear server-side role checks present. Verify deployment account role membership operationally. |
| MVC CSRF | MVC mutation actions such as reservation actions, settings, fine payment, account registration and user management use POST and `[ValidateAntiForgeryToken]`. Razor form Tag Helpers are used for post forms. | Positive control for MVC form paths. |
| Input validation | ViewModels and DTOs use required, range, string length, email, phone, URL, compare, and regex validation; domain service repeats state-dependent rules for borrowing/payment/reservation. | Validation coverage is broad; keep server-side validation as authoritative. |
| SQL injection | Business queries use EF LINQ and parameterized EF operations. Source search found no `FromSqlRaw`/`ExecuteSqlRaw` use. | No SQL injection issue confirmed by source review. |
| Book image uploads | MVC book upload constrains JPG/JPEG/PNG/WEBP, checks actual file signature, generates GUID filenames, uses a managed directory, limits size, checks canonical paths, and avoids trusting the uploaded name. | Good control for MVC upload path. API book DTO accepts a string cover path, so API validation parity needs review. |
| Telegram token | Token is protected with ASP.NET Core Data Protection before database storage; status model uses `HasBotToken` instead of returning token; typed settings view masks it; configuration supports environment/user-secrets; Telegram HTTP client logging removed. | Good protection observed. Ensure Data Protection key ring persists across restarts/instances so the protected value remains decryptable. |
| Error handling/logging | Telegram diagnostics in prior integration work redact/bound error text and avoid token/chat values; background processing logs a generic retry warning. | No secret leakage found in reviewed logging patterns. Continue avoiding raw exception/config dumps. |
| Razor output | Standard Razor encoding is used. Raw output search found localized resource strings and a JSON-serialized dashboard chart payload; no raw user-controlled entity field was found in the searched raw-output locations. | No direct XSS confirmed by this scan; keep resource text trusted and JSON encoding intact. |

## Findings and review items

| ID | Severity | Finding | Evidence | Recommendation | Migration / data impact |
|---|---|---|---|---|---|
| SEC-1 | Medium, verify | API mutation endpoints use cookie-based ASP.NET Core Identity authorization but do not show MVC antiforgery attributes. The API controllers are `[ApiController]` and accept API-style payloads; exploitability depends on cookie SameSite, content-type handling, CORS, and browser request paths. | `ApiControllers\*ApiController.cs`, `Program.cs` Identity cookie setup. | Explicitly document intended API auth (cookie vs bearer). If cookies are accepted from browsers, implement a CSRF defense or prove same-site/CORS/content-type protections with security tests. Do not claim exploitable without testing. | No DB migration. |
| SEC-2 | Medium | Regular borrow and fine-payment flows have source-level race conditions that can cause duplicate active copy assignments or inconsistent payment totals. These are integrity/security concerns even though no corrupt row was observed. | `Services\BorrowingService.cs`: read/check then tracked `Status`/`AmountPaid` writes; no conditional compare-and-set for these paths. | Use atomic conditional updates/locking/concurrency tokens and add integration tests with concurrent requests. | Application change; a DB constraint/index may be required after duplicate-data checks. |
| SEC-3 | Medium, verify | Data Protection is registered, but explicit key persistence/configuration is not visible in `Program.cs`. A transient/container/multi-instance deployment may not retain compatible keys needed to decrypt saved Telegram tokens. | `Program.cs`; `TelegramNotificationService` uses `CreateProtector` for saved bot token. | Persist and protect the key ring in the deployment’s durable, access-controlled storage; test token decryption after restart/instance failover. | No DB schema change; deployment configuration. |
| SEC-4 | Low/Medium | API book input accepts `CoverImagePath` as a client string while MVC upload path validates bytes and generated names. | `DTOs\BookInputDto.cs`, `ApiControllers\BooksApiController.cs`, `Controllers\BooksController.cs`. | Restrict API cover updates to managed uploads or validate the accepted path/source consistently. | No migration; existing URLs/paths must remain supported. |
| SEC-5 | Low, verify | `UsersController` uses a fixed protected-admin email while bootstrap admin email comes from configuration. | `Controllers\UsersController.cs`, `Startup\IdentitySeeder.cs`. | Define protected administrator using immutable account ID/role policy or align configured email; verify deployed bootstrap account. | No migration if policy-only; account data not altered by this audit. |
| SEC-6 | Medium operational | Missing live outbox table prevents intended durable Telegram delivery/retry; background worker catches/logs failure and retries every interval. | Live DB migration history; `TelegramNotificationBackgroundService.cs`; outbox entity/migration. | Back up and apply the existing outbox migration only after explicit approval; monitor after migration. | Additive migration required; no drops or data reset. |

## Security properties not verified

- Actual production role membership, Admin account, DB grants, hosting topology, TLS termination, secrets provider, CORS policy, cookie SameSite/Secure settings, Data Protection key retention, and audit-log retention were not queried.
- No penetration test, browser CSRF reproduction, dynamic XSS test, image-parser fuzzing, or concurrent-load test was run.
- Database integrity was checked through FKs and aggregates, but cross-table data privacy policy and least-privilege DB grants were outside available evidence.

## Secret handling

No connection string, password, Telegram bot token, or sensitive account value is printed in this report. Use deployment User Secrets/environment variables or a dedicated secret store; never put real credentials in source-controlled settings or logs.