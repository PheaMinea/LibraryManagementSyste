# Admin Dashboard Frontend Audit

## Scope and method

Static source audit of the Admin experience and the actual MVC pages it can reach. Admin uses the common `Views/Shared/_Layout.cshtml` and `Views/Dashboard/Index.cshtml`; Admin-only areas are Users, Roles, and System Settings. Values and route behavior were traced through the corresponding MVC controllers and view models. No application code, database, or authorization rules were changed. No browser session or live database was used, so rendered values and pixel behavior are not runtime-verified.

## Dashboard overview

`Views/Dashboard/Index.cshtml` displays eight live metric cards (titles, copies, members, borrowed, overdue, pending reservations, outstanding fines, and fine payments), monthly borrowing, category and copy-status charts, and recent circulation. `Controllers/DashboardController.cs` derives these values from EF Core queries; no hardcoded dashboard statistics were found. Three chart instances are initialized from serialized view-model data. The category chart has a no-data state; the monthly and copy-status chart canvases do not have a visible fallback. The cards use existing routes and the recent borrowings section has an empty state.

## Admin page inventory reviewed

- Dashboard: `Views/Dashboard/Index.cshtml`.
- Books and copy operations: `Views/Books/Index.cshtml`, `Create.cshtml`, `Edit.cshtml`, `Details.cshtml`, `Delete.cshtml`, `_BookForm.cshtml`. Copy inventory/add/withdraw operations are embedded in Book Details; no separate MVC copy-list view/controller exists.
- Authors: `Views/Authors/Index.cshtml`, `Create.cshtml`, `Edit.cshtml`, `Details.cshtml`, `Delete.cshtml`, `_AuthorForm.cshtml`.
- Categories: `Views/Categories/Index.cshtml`, `Create.cshtml`, `Edit.cshtml`, `Delete.cshtml`, `_CategoryForm.cshtml`. No Category Details action/view exists.
- Members: `Views/Roles/Members/Index.cshtml`, `Create.cshtml`, `Edit.cshtml`, `Details.cshtml`, `Delete.cshtml`, `_MemberForm.cshtml` (served by `MembersController`).
- Borrowings/returns: `Views/Borrowings/Index.cshtml`, `Create.cshtml`, `Details.cshtml`; selected returns are submitted from Borrowing Details.
- Reservations: `Views/Reservations/Index.cshtml`, `Create.cshtml`, `Details.cshtml`.
- Fines/payments: `Views/Fines/Index.cshtml`, `Details.cshtml`, `Pay.cshtml`; payment records are also reported under Reports.
- Reports: `Views/Reports/Index.cshtml`, `AvailableBooks.cshtml`, `Borrowings.cshtml`, `Fines.cshtml`, `Members.cshtml`, `Overdue.cshtml`, `Payments.cshtml`, `PopularBooks.cshtml`, `Returns.cshtml`.
- User/role administration: `Views/Users/Index.cshtml`, `Create.cshtml`, `Edit.cshtml`, `_UserCreateForm.cshtml`; `Views/Roles/Index.cshtml`.
- Settings: `Views/SystemSettings/Index.cshtml`, `_TelegramSettings.cshtml`.
- Account security/access feedback: `Views/Account/ChangePassword.cshtml`, `Views/Account/AccessDenied.cshtml`.
- Shared shell/components: `Views/_ViewStart.cshtml`, `Views/Shared/_Layout.cshtml`, `_Pagination.cshtml`, `_ValidationScriptsPartial.cshtml`.

## Findings

### A-01 — Admin and Staff share a general-purpose dashboard

- **Type:** UI/UX improvement; missing role-specific dashboard functionality.
- **Module / page:** Dashboard overview.
- **Razor view:** `Views/Dashboard/Index.cshtml`.
- **Layout:** `Views/Shared/_Layout.cshtml`.
- **Controller / route:** `DashboardController.Index`, `GET /Dashboard/Index`.
- **Problem:** There is one dashboard view and one set of general library-wide KPIs for Admin, Librarian, and Staff. No separate Staff dashboard, daily borrowing/return section, or role-specific activity/notification view exists in the MVC tree.
- **Evidence:** `DashboardController` is authorized for all three roles (`Controllers/DashboardController.cs:11`) and returns the same view at line 82; the view renders the same eight metrics/charts/recent circulation for every role (`Views/Dashboard/Index.cshtml:12-67`).
- **Severity:** Medium.
- **Recommended solution:** Keep the existing shared visual shell, but only add role-specific content or quick actions after confirming the approved Staff workflow; do not create speculative routes.
- **Code modification required:** Yes, if role-specific dashboard behavior is approved.
- **Potential effect on existing functionality:** Could change dashboard contents/links by role; existing data queries and routes should be retained.

### A-02 — Admin is labeled as being in the Staff workspace

- **Type:** Confirmed UI labeling bug.
- **Module / page:** Authenticated Admin shell, all Admin pages.
- **Razor view:** `Views/Shared/_Layout.cshtml`.
- **Layout:** `Views/Shared/_Layout.cshtml`.
- **Controller / route:** Shared by all authenticated MVC routes.
- **Problem:** The sidebar footer and page footer use Staff Workspace text for Admin and Librarian as well as Staff.
- **Evidence:** `Views/Shared/_Layout.cshtml:70` renders `STAFF_WORKSPACE` unconditionally; line 134 similarly renders `STAFF_WORKSPACE_FOOTER`. Only the profile role at lines 10-11 is role-aware.
- **Severity:** Low.
- **Recommended solution:** Use neutral workspace wording or select the footer label from the authenticated role while preserving the existing translations.
- **Code modification required:** Yes.
- **Potential effect on existing functionality:** Text-only; no route or business behavior impact.

### A-03 — Several dashboard cards navigate to unfiltered, broader lists

- **Type:** UI/UX improvement; navigation specificity gap.
- **Module / page:** Dashboard metric cards.
- **Razor view:** `Views/Dashboard/Index.cshtml`.
- **Layout:** `Views/Shared/_Layout.cshtml`.
- **Controller / route:** Books, Borrowings, and Reservations `Index` actions.
- **Problem:** The Book Copies card opens the general Books list; Overdue Books opens the unfiltered Borrowings list; Pending Reservations opens the unfiltered Reservations list. These destinations do not preserve the metric’s specific subset.
- **Evidence:** Card links at `Views/Dashboard/Index.cshtml:14,17-18`; the relevant index actions accept search/page but no overdue or pending status filter (`Controllers/BorrowingsController.cs:25-56`, `Controllers/ReservationsController.cs:26-56`).
- **Severity:** Low.
- **Recommended solution:** Either label these as overview links or, if approved functionality exists, pass an existing filter to the same module. Do not invent a copy-management endpoint.
- **Code modification required:** Optional; yes if filtered destinations are approved.
- **Potential effect on existing functionality:** Could alter only card destinations and query parameters.

### A-04 — Charts depend on an external CDN with no visible fallback

- **Type:** Conditional frontend reliability issue / optional enhancement.
- **Module / page:** Dashboard charts.
- **Razor view:** `Views/Dashboard/Index.cshtml`.
- **Layout:** `Views/Shared/_Layout.cshtml`.
- **Controller / route:** `DashboardController.Index`.
- **Problem:** If the Chart.js CDN cannot load, the dashboard silently skips chart initialization and leaves the chart canvases without an explanation or tabular alternative.
- **Evidence:** Chart.js is fetched from jsDelivr at `Views/Dashboard/Index.cshtml:70-71`; the script returns when `window.Chart` is absent at lines 73-76.
- **Severity:** Medium (conditional on external network availability).
- **Recommended solution:** Consider a locally served pinned dependency or render a meaningful fallback/table when chart initialization is unavailable.
- **Code modification required:** Yes for a fallback or dependency change.
- **Potential effect on existing functionality:** Changes chart delivery/rendering; validate chart parity and deployment behavior.

### A-05 — Breadcrumbs are absent from the shared Admin shell

- **Type:** UI/UX improvement.
- **Module / page:** Admin navigation and page context.
- **Razor view:** `Views/Shared/_Layout.cshtml` and individual page headings.
- **Layout:** `Views/Shared/_Layout.cshtml`.
- **Controller / route:** Shared MVC routes.
- **Problem:** The shell displays a page title, but no breadcrumb trail. Detail/form pages rely on individual back links, and list pages do not provide a parent path.
- **Evidence:** The header renders only the title at `Views/Shared/_Layout.cshtml:82`; page content begins at line 113. No breadcrumb component/partial was found in the Admin/Staff views.
- **Severity:** Low.
- **Recommended solution:** Consider a compact breadcrumb component for deeper workflows while retaining the current page titles and back links.
- **Code modification required:** Optional.
- **Potential effect on existing functionality:** Visual/navigation-only if implemented without changing routes.

### A-06 — Several management pages use English literals instead of localization resources

- **Type:** Confirmed UI consistency/localization issue.
- **Module / page:** Author, Category, Member, and Reservation management.
- **Razor view:** `Views/Authors/{Create,Edit,Delete,Details}.cshtml`; `Views/Categories/{Create,Edit,Delete}.cshtml`; `Views/Roles/Members/{Create,Edit,Delete}.cshtml`; `Views/Reservations/Details.cshtml`.
- **Layout:** `Views/Shared/_Layout.cshtml`.
- **Controller / route:** Authors, Categories, Members, and Reservations MVC actions.
- **Problem:** These pages contain hardcoded English titles, prompts, buttons, and details labels while other pages use the `T` localizer and the shell supports English and Khmer.
- **Evidence:** Examples include literal title/body strings in `Views/Authors/Details.cshtml:3-6`, `Views/Categories/Create.cshtml:3-6`, `Views/Roles/Members/Edit.cshtml:3-6`, and most of `Views/Reservations/Details.cshtml:3-46`.
- **Severity:** Medium for Khmer users; Low otherwise.
- **Recommended solution:** Move visible copy to the existing shared resource/localization convention and verify both supported cultures.
- **Code modification required:** Yes (views and resource entries).
- **Potential effect on existing functionality:** Text-only; ensure missing resource keys do not alter action URLs or validation.

## Confirmed positive observations and limits

- The dashboard metrics are bound to `DashboardViewModel` values populated from database queries; no fake or hardcoded metric values were found.
- KPI cards include icons and existing MVC route targets. Category distribution has an empty state; recent borrowing data has an empty state.
- This was a source audit, not a live-data correctness test. Chart rendering, KPI values against production data, and viewport screenshots remain unverified.