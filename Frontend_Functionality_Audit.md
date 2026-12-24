# Frontend Functionality Audit

## Scope and method

Static inspection of Razor interactions, client JavaScript, MVC action routes, filters, pagination, form validation, confirmations, chart initialization, and shared navigation. No application was run, so no click-through, live form submission, database-result, or browser-console test is claimed.

## Findings

### F-01 — Unpaid fine filter is lost when paging

- **Type:** Confirmed functional bug.
- **Module / page:** Fine Management and Reports/Fines.
- **Razor view:** `Views/Fines/Index.cshtml`, `Views/Reports/Fines.cshtml`, `Views/Shared/_Pagination.cshtml`.
- **Layout:** `Views/Shared/_Layout.cshtml`.
- **Controller / route:** `FinesController.Index`; `ReportsController.Fines`.
- **Problem:** Both views have an `unpaid` filter, but pagination links do not carry it. When a filtered result has multiple pages, Next/Previous returns to the unfiltered result set.
- **Evidence:** Unpaid toggles in `Views/Fines/Index.cshtml:8` and `Views/Reports/Fines.cshtml:7`; their pagination partial calls omit `unpaid` (`Fines/Index.cshtml:24`, Reports/Fines line 7). The shared partial only routes page/search/category/from/to (`Views/Shared/_Pagination.cshtml:5-7`); `PageLinkViewModel` has no unpaid field (`ViewModels/CatalogViewModels.cs:19-28`). Both controllers accept and apply the `unpaid` parameter (`Controllers/FinesController.cs:23-39`, `Controllers/ReportsController.cs:97-121`).
- **Severity:** Medium.
- **Recommended solution:** Preserve `unpaid` in pagination for both endpoints, either by extending the page-link model or using a purpose-built filter-preserving pager. Verify first/last and empty-result behavior.
- **Code modification required:** Yes (view model/partial and two calling views, or a focused pager).
- **Potential effect on existing functionality:** Fixes navigation while retaining the selected filter; ensure unfiltered lists remain unchanged.

### F-02 — Staff Reports navigation and Fine Payments card lead to access-denied routes

- **Type:** Confirmed navigation bug.
- **Module / page:** Shared sidebar and Dashboard Fine Payments KPI.
- **Razor view:** `Views/Shared/_Layout.cshtml`, `Views/Dashboard/Index.cshtml`.
- **Layout:** `Views/Shared/_Layout.cshtml`.
- **Controller / route:** `ReportsController`.
- **Problem:** Reports is linked for Staff in the sidebar, and the dashboard Fine Payments card links to Reports/Payments, although the controller rejects Staff.
- **Evidence:** `_Layout.cshtml:58-64`; `Views/Dashboard/Index.cshtml:20`; `ReportsController.cs:10`.
- **Severity:** Medium.
- **Recommended solution:** Align the sidebar and KPI destination with Admin/Librarian authorization. For Staff, hide the KPI link or use the existing authorized Fines index only if that destination is approved; keep the server-side gate.
- **Code modification required:** Yes.
- **Potential effect on existing functionality:** No change to report behavior or permissions if Staff entry points are hidden or retargeted to an already-authorized module.

### F-03 — Staff sees Author/Category delete controls that cannot succeed

- **Type:** Confirmed frontend action mismatch.
- **Module / page:** Authors and Categories.
- **Razor view:** `Views/Authors/Index.cshtml`, `Views/Authors/Details.cshtml`, `Views/Authors/Delete.cshtml`, `Views/Categories/Index.cshtml`, `Views/Categories/Delete.cshtml`.
- **Layout:** `Views/Shared/_Layout.cshtml`.
- **Controller / route:** `AuthorsController.Delete`, `CategoriesController.Delete`.
- **Problem:** Staff can open delete confirmation UI, but cannot pass the protected POST action. Similar Book/Member controls are hidden for Staff.
- **Evidence:** Unconditional links in the listed views; delete POST restrictions in `Controllers/AuthorsController.cs:123-126` and `CategoriesController.cs:108-111`.
- **Severity:** Medium.
- **Recommended solution:** Hide unusable controls and align confirmation GET policy with the existing POST policy.
- **Code modification required:** Yes.
- **Potential effect on existing functionality:** No permission broadening; Admin/Librarian delete workflow remains.

### F-04 — Dashboard KPI links open broad lists rather than metric-filtered results

- **Type:** UI/UX improvement.
- **Module / page:** Dashboard.
- **Razor view:** `Views/Dashboard/Index.cshtml`.
- **Layout:** `Views/Shared/_Layout.cshtml`.
- **Controller / route:** Books, Borrowings, Reservations index actions.
- **Problem:** The copies, overdue, and pending cards do not filter their destination lists. The links are valid module routes, not broken routes.
- **Evidence:** Card links at `Views/Dashboard/Index.cshtml:14,17-18`; list action signatures at `BooksController.cs:35`, `BorrowingsController.cs:25`, and `ReservationsController.cs:26`.
- **Severity:** Low.
- **Recommended solution:** Clarify these as module overview links or use approved filters that already exist; do not invent a standalone copies route.
- **Code modification required:** Optional.
- **Potential effect on existing functionality:** May change only card destinations/query strings.

### F-05 — Payment report rows link to a generic fine list, not the related payment/fine

- **Type:** UI/UX improvement.
- **Module / page:** Reports/Payments.
- **Razor view:** `Views/Reports/Payments.cshtml`.
- **Layout:** `Views/Shared/_Layout.cshtml`.
- **Controller / route:** `ReportsController.Payments`, `FinesController.Index`.
- **Problem:** Every payment row repeats the same “Fine and Payments” link to the general fine list; the payment report row has no per-row navigation to the associated fine.
- **Evidence:** The row action is hardwired to `Fines/Index` at `Views/Reports/Payments.cshtml:6`; controller projects payment identifiers but not a fine identifier (`Controllers/ReportsController.cs:154-157`).
- **Severity:** Low.
- **Recommended solution:** If payment-to-fine navigation is desired, include an approved fine ID in the report row/view model and link to Fine Details; otherwise remove the redundant row action.
- **Code modification required:** Optional.
- **Potential effect on existing functionality:** Adds/removes navigation only; no payment values should change.

### F-06 — Search, filter, pagination and form feedback are present but sorting/modals are not

- **Type:** Optional enhancement / scope note.
- **Module / page:** Admin/Staff tables and forms.
- **Razor view:** `Views/Books/Index.cshtml`, `Views/Authors/Index.cshtml`, `Views/Categories/Index.cshtml`, `Views/Roles/Members/Index.cshtml`, `Views/Borrowings/Index.cshtml`, `Views/Reservations/Index.cshtml`, `Views/Fines/Index.cshtml`, `Views/Reports/Index.cshtml`, `Views/Users/Index.cshtml` and corresponding form views.
- **Layout:** `Views/Shared/_Layout.cshtml`.
- **Controller / route:** Corresponding MVC index/actions.
- **Problem:** Search/filter and Prev/Next pagination exist; no table sorting controls or Bootstrap modal interactions were found in Admin/Staff pages. Confirmations use browser `confirm()` in Settings/Reservation flows. Loading feedback is used on login/registration, not the management forms.
- **Evidence:** Search/filter forms in list views; `Views/Shared/_Pagination.cshtml`; grep of Admin/Staff views found no `data-bs-toggle="modal"`, modal markup, sort controls, or `data-loading-text` on management forms. `wwwroot/js/site.js:73-80` only reacts when a form button opts in.
- **Severity:** Low (not a defect absent an approved requirement).
- **Recommended solution:** Add sorting, a modal, or submit loading feedback only where requested and after usability review; current CRUD forms already use server/client validation patterns.
- **Code modification required:** Optional.
- **Potential effect on existing functionality:** Could alter table interactions; avoid replacing current form/action routes.

## Interaction checks from source

- Topbar catalog search submits GET `search` to Books/Index; Books controller accepts that parameter.
- Book, member, author, category, borrowing, reservation, fine, and user lists have view-specific search/filter behavior; pagers preserve the filters they are designed for except the `unpaid` defect above.
- Borrowing return, reservation create/cancel/approve/reject, fine payment, book/copy operations, user status, settings, and logout post to existing MVC actions. The inspected POST actions use antiforgery validation; forms use MVC form tag helpers or explicit antiforgery tokens.
- Dashboard data is dynamic from EF queries. Chart initialization depends on external Chart.js and has a silent missing-library path (also documented in the dashboard and responsive reports).
- Static route review found no other definite mismatched action in the links examined. Runtime click-through and success/error rendering remain untested.