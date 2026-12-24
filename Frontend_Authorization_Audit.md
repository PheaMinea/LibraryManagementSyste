# Frontend Authorization Audit

## Scope and method

Compared role-conditioned Razor output with MVC controller/action authorization, POST antiforgery validation, and sensitive fields rendered in the Admin/Staff workspace. This is a source review only; no role-authenticated browser testing was performed. No authorization rules were changed.

## Authorization matrix observed

| Module | Admin | Librarian | Staff | Evidence |
|---|---:|---:|---:|---|
| Dashboard | Yes | Yes | Yes | `DashboardController.cs:11` |
| Books, Authors, Categories, Members, Borrowings, Reservations, Fines | Yes | Yes | Yes | Corresponding MVC controller class attributes |
| Reports | Yes | Yes | No | `ReportsController.cs:10` |
| Users, Roles, System Settings | Yes | No | No | Controller class attributes in `UsersController.cs:11`, `RolesController.cs:10`, `SystemSettingsController.cs:11` |
| Reservation Approve/Reject | Yes | No | No | `ReservationsController.cs:151-153,176-178` |
| Delete books/authors/categories/members and withdraw copies | Yes | Yes | No | Action-level attributes on destructive POSTs; see findings |

## Findings

### Z-01 — Staff can see Reports navigation and the Fine Payments card, but cannot access Reports

- **Type:** Confirmed role-visibility mismatch; access control itself is enforced.
- **Module / page:** Sidebar navigation and Dashboard Fine Payments KPI.
- **Razor view:** `Views/Shared/_Layout.cshtml`, `Views/Dashboard/Index.cshtml`.
- **Layout:** `Views/Shared/_Layout.cshtml`.
- **Controller / route:** `ReportsController`.
- **Problem:** Staff sees Reports in the sidebar and a Fine Payments KPI link to Reports/Payments; both destinations are denied by server authorization.
- **Evidence:** The Reports link is rendered for every authenticated role at `_Layout.cshtml:58`; the Fine Payments card targets `Reports/Payments` at `Views/Dashboard/Index.cshtml:20`; the controller limits Reports to Admin/Librarian at `Controllers/ReportsController.cs:10`.
- **Severity:** Medium.
- **Recommended solution:** Make the menu role condition match the controller. For Staff, hide the KPI link or use the existing authorized Fines index only if approved; do not remove Reports authorization unless report data permissions are separately approved.
- **Code modification required:** Yes for UI visibility; controller change only with explicit permission approval.
- **Potential effect on existing functionality:** Hiding/retargeting Staff entry points has no server behavior effect; widening access increases data visibility.

### Z-02 — Delete confirmation UI is not consistently aligned with destructive-action roles

- **Type:** Confirmed UI authorization mismatch; no confirmed destructive-action bypass.
- **Module / page:** Books, Authors, Categories, Members.
- **Razor view:** `Views/Books/Index.cshtml`, `Views/Books/Delete.cshtml`, `Views/Authors/Index.cshtml`, `Views/Authors/Details.cshtml`, `Views/Authors/Delete.cshtml`, `Views/Categories/Index.cshtml`, `Views/Categories/Delete.cshtml`, `Views/Roles/Members/Index.cshtml`, `Views/Roles/Members/Delete.cshtml`.
- **Layout:** `Views/Shared/_Layout.cshtml`.
- **Controller / route:** `BooksController.Delete`, `AuthorsController.Delete`, `CategoriesController.Delete`, `MembersController.Delete`.
- **Problem:** Author/Category delete links are visible to Staff although their POSTs are restricted; the GET confirmation for Books is reachable by Staff directly although its list control is hidden. Member delete GET/POST are both Admin/Librarian-only and the list control is hidden for Staff.
- **Evidence:** Author/Category list links are unconditional (`Authors/Index.cshtml:17`, `Categories/Index.cshtml:17`); Book and Member lists conditionally hide delete (`Books/Index.cshtml:34`, `Roles/Members/Index.cshtml:23`). Destructive POSTs are role-restricted (`BooksController.cs:275-278`, `AuthorsController.cs:123-126`, `CategoriesController.cs:108-111`, `MembersController.cs:185-196`). Book/Author/Category GET confirmation actions lack an equivalent per-action role attribute; Members GET has one (`MembersController.cs:185-190`).
- **Severity:** Medium for UI mismatch; Low security impact in the inspected code because destructive POST actions remain protected.
- **Recommended solution:** Hide Staff delete links consistently and apply the existing Admin/Librarian policy to confirmation GETs. Preserve all existing POST role restrictions.
- **Code modification required:** Yes.
- **Potential effect on existing functionality:** Confirmation visibility changes; no intended change to the set of roles allowed to delete.

### Z-03 — Admin-only areas are hidden and protected server-side

- **Type:** Verified positive control; no finding requiring a fix.
- **Module / page:** Users, Roles, System Settings, Admin password change.
- **Razor view:** `Views/Shared/_Layout.cshtml`, `Views/Users/{Index,Create,Edit}.cshtml`, `Views/Roles/Index.cshtml`, `Views/SystemSettings/Index.cshtml`, `_TelegramSettings.cshtml`, `Views/Account/{ChangePassword,AccessDenied}.cshtml`.
- **Layout:** `Views/Shared/_Layout.cshtml`.
- **Controller / route:** Users, Roles, SystemSettings, Account ChangePassword.
- **Problem:** None observed. Admin navigation is conditional, and the matching controllers/actions enforce Admin authorization.
- **Evidence:** Admin-only sidebar group at `_Layout.cshtml:59-65`; class attributes at `UsersController.cs:11`, `RolesController.cs:10`, `SystemSettingsController.cs:11`; ChangePassword actions at `AccountController.cs:224-231`.
- **Severity:** Low (informational).
- **Recommended solution:** Retain both conditional UI visibility and server-side authorization.
- **Code modification required:** No.
- **Potential effect on existing functionality:** None.

### Z-04 — Reservation approval visibility matches the Admin-only server policy

- **Type:** Verified positive control.
- **Module / page:** Reservation details.
- **Razor view:** `Views/Reservations/Details.cshtml`.
- **Layout:** `Views/Shared/_Layout.cshtml`.
- **Controller / route:** `ReservationsController.Approve` and `Reject`.
- **Problem:** None observed for Approve/Reject. The Staff page does not display those controls and the server also denies their POSTs.
- **Evidence:** Razor role guard at `Views/Reservations/Details.cshtml:37`; server attributes at `Controllers/ReservationsController.cs:151-153,176-178`.
- **Severity:** Low (informational).
- **Recommended solution:** Keep UI and controller role checks aligned.
- **Code modification required:** No.
- **Potential effect on existing functionality:** None.

### Z-05 — Antiforgery and secret-field handling are present in inspected forms

- **Type:** Verified positive control; no confirmed issue.
- **Module / page:** CRUD, payment, settings, account and logout forms.
- **Razor view:** Relevant POST forms; notably `Views/SystemSettings/_TelegramSettings.cshtml`.
- **Layout:** `Views/Shared/_Layout.cshtml`.
- **Controller / route:** Corresponding MVC POST actions.
- **Problem:** No omission was confirmed in the inspected forms/actions. Core POST actions carry `[ValidateAntiForgeryToken]`; the Telegram partial also emits explicit tokens. The Telegram bot token input is a password field and the configured token is not emitted as its value.
- **Evidence:** MVC POST attributes appear across the controllers (for example `BooksController.cs:120-122`, `BorrowingsController.cs:89-91`, `FinesController.cs:81-83`, `AccountController.cs:264-267`); Telegram token handling at `Views/SystemSettings/_TelegramSettings.cshtml:20-30,44-55`.
- **Severity:** Low (informational).
- **Recommended solution:** Preserve antiforgery validation and masked/no-value secret rendering during future UI changes.
- **Code modification required:** No.
- **Potential effect on existing functionality:** None.

## Security conclusion

No Critical or High server-side authorization bypass was confirmed in the inspected Admin/Staff MVC pages. The Reports menu and delete-confirmation presentation are UI mismatches; the relevant server-side route/write restrictions remain in place. Admin-only user/role/settings controllers are protected. The review does not substitute for authenticated runtime role testing or a broader application security assessment.