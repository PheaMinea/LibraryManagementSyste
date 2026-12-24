# Staff Dashboard Frontend Audit

## Scope and method

Static audit of the Staff experience as implemented. There is no separate Staff dashboard/controller/layout: Staff uses the common `Views/Shared/_Layout.cshtml`, `Views/Dashboard/Index.cshtml`, and the same book, member, borrowing, reservation, fine, and report view folders according to controller authorization. No application code or database was changed. No interactive browser session or live database was available, so behavior is assessed from Razor, JavaScript, CSS, and controller source.

## Staff view inventory reviewed

Staff-authorized pages include Dashboard; Books list/create/edit/details and embedded copy operations; Authors list/create/edit/details; Categories list/create/edit; Members list/create/edit/details; Borrowings list/create/details (returns from details); Reservations list/create/details; and Fines list/details/payment. Reports views exist but are not Staff-authorized. Users, Roles, and System Settings are Admin-only. Exact view paths and common partial/layout inventory are listed in `Admin_Staff_UI_Comparison.md`.

## Findings

### S-01 — Staff sees Reports links that are denied by the route

- **Type:** Confirmed navigation/authorization visibility bug (not an authorization bypass).
- **Module / page:** Shared sidebar and Dashboard Fine Payments KPI.
- **Razor view:** `Views/Shared/_Layout.cshtml`, `Views/Dashboard/Index.cshtml`.
- **Layout:** `Views/Shared/_Layout.cshtml`.
- **Controller / route:** `ReportsController`, `GET /Reports/Index` and all Reports actions.
- **Problem:** Staff is shown Reports in the shared sidebar and the Dashboard’s Fine Payments card, but those destinations accept only Admin and Librarian. Following either link leads to Access Denied.
- **Evidence:** Reports link is outside the Admin-only block at `Views/Shared/_Layout.cshtml:57-64`; the Fine Payments card targets `Reports/Payments` at `Views/Dashboard/Index.cshtml:20`; `ReportsController` has `[Authorize(Roles = "Admin,Librarian")]` at `Controllers/ReportsController.cs:10`.
- **Severity:** Medium.
- **Recommended solution:** Render the Reports menu link for Admin/Librarian only and hide or, if approved, retarget the Staff Fine Payments card to the existing authorized Fines index. Preserve Reports controller authorization either way.
- **Code modification required:** Yes (layout only if Staff should not have access; controller too only if permission is changed by approval).
- **Potential effect on existing functionality:** Hiding/retargeting Staff entry points does not change server access; changing controller roles would broaden data access and must be approved separately.

### S-02 — Author and Category delete controls invite Staff to an operation they cannot submit

- **Type:** Confirmed UI authorization mismatch; state-changing actions remain protected.
- **Module / page:** Author list/details and Category list.
- **Razor view:** `Views/Authors/Index.cshtml`, `Views/Authors/Details.cshtml`, `Views/Authors/Delete.cshtml`, `Views/Categories/Index.cshtml`, `Views/Categories/Delete.cshtml`.
- **Layout:** `Views/Shared/_Layout.cshtml`.
- **Controller / route:** `AuthorsController.Delete` and `CategoriesController.Delete`.
- **Problem:** Staff sees Delete links and may reach the confirmation screen, but the POST action is restricted to Admin/Librarian; submitting as Staff is denied. By contrast, Book and Member list views hide their delete controls for Staff.
- **Evidence:** Unconditional author/category delete links at `Views/Authors/Index.cshtml:17`, `Views/Authors/Details.cshtml:5`, and `Views/Categories/Index.cshtml:17`; class-level access includes Staff (`Controllers/AuthorsController.cs:10`, `Controllers/CategoriesController.cs:10`), while `DeleteConfirmed` is Admin/Librarian-only (`AuthorsController.cs:123-126`, `CategoriesController.cs:108-111`).
- **Severity:** Medium.
- **Recommended solution:** Hide these controls for Staff, consistent with Books/Members, and align the GET confirmation action with the existing Admin/Librarian policy. Do not relax POST authorization.
- **Code modification required:** Yes.
- **Potential effect on existing functionality:** No intended change to delete permissions; only removes unusable Staff controls and aligns confirmation visibility.

### S-03 — The Staff landing page is general library reporting, not a Staff workflow dashboard

- **Type:** Missing role-specific workflow content / UI/UX improvement.
- **Module / page:** Dashboard overview.
- **Razor view:** `Views/Dashboard/Index.cshtml`.
- **Layout:** `Views/Shared/_Layout.cshtml`.
- **Controller / route:** `DashboardController.Index`.
- **Problem:** Staff sees the same library-wide counts, charts, and recent borrowings as Admin. No separate daily borrowing/returns, staff activity, or staff notification section exists in the MVC views. These sections are not assumed to be requirements of the current application; they are absent from the actual implementation.
- **Evidence:** One view renders all dashboard content at `Views/Dashboard/Index.cshtml:7-67`; the controller authorizes Admin, Librarian, and Staff and returns that view (`Controllers/DashboardController.cs:11-12,82`).
- **Severity:** Medium.
- **Recommended solution:** If a distinct Staff workflow is approved, add role-specific content to the existing design system and only use existing controller/service data. No new route should be added without approval.
- **Code modification required:** Yes, if approved.
- **Potential effect on existing functionality:** Could change what Staff sees on Dashboard; preserve common links and current KPI calculations.

### S-04 — Staff-facing pages have inconsistent localization

- **Type:** Confirmed UI consistency/localization issue.
- **Module / page:** Reservation details, Author and Category management, Member create/edit/delete.
- **Razor view:** `Views/Reservations/Details.cshtml`; `Views/Authors/{Create,Edit,Delete,Details}.cshtml`; `Views/Categories/{Create,Edit,Delete}.cshtml`; `Views/Roles/Members/{Create,Edit,Delete}.cshtml`.
- **Layout:** `Views/Shared/_Layout.cshtml`.
- **Controller / route:** Reservations, Authors, Categories, and Members.
- **Problem:** Visible copy is hardcoded in English on these pages, although the shell uses the current UI culture and other views use `T` resource lookups.
- **Evidence:** Literal labels and titles appear in `Views/Reservations/Details.cshtml:3-46` and `Views/Roles/Members/Create.cshtml:3-6`; corresponding localized pages use `T[...]`.
- **Severity:** Medium for Khmer users; Low otherwise.
- **Recommended solution:** Replace literals with existing shared resource keys and verify Khmer and English rendering.
- **Code modification required:** Yes (views/resources).
- **Potential effect on existing functionality:** Text-only if route/form names remain unchanged.

### S-05 — Staff dashboard quick links do not consistently narrow to the displayed metric

- **Type:** UI/UX improvement.
- **Module / page:** Dashboard cards.
- **Razor view:** `Views/Dashboard/Index.cshtml`.
- **Layout:** `Views/Shared/_Layout.cshtml`.
- **Controller / route:** Books, Borrowings, Reservations index actions.
- **Problem:** The Book Copies, Overdue Books, and Pending Reservations cards open broader lists rather than a copy-specific, overdue-only, or waiting-only result. There is no dedicated MVC Book Copies list route.
- **Evidence:** Card targets at `Views/Dashboard/Index.cshtml:14,17-18`; Borrowings and Reservations index signatures do not accept status filters (`Controllers/BorrowingsController.cs:25`, `Controllers/ReservationsController.cs:26`).
- **Severity:** Low.
- **Recommended solution:** Clarify that these cards open module overviews, or use approved existing query filters; continue to manage copies through Book Details unless an approved feature is added.
- **Code modification required:** Optional.
- **Potential effect on existing functionality:** Could change dashboard navigation only.

## Staff-specific positive observations

- Staff can access circulation, fine payment, member, and catalog pages according to the MVC class-level role attributes. Reservation Approve/Reject controls are only rendered for Admin and the corresponding POST actions are also Admin-only.
- Staff does not see Users, Roles, or Settings navigation; the matching controllers enforce Admin-only access.
- Staff can return items from Borrowing Details; no separate Return page or route exists, and no such page is reported as a broken link.