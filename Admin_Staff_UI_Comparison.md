# Admin vs Staff UI Comparison

## Executive comparison

Admin and Staff are role views over one MVC workspace, not two separately implemented dashboards. Both use `Views/Shared/_Layout.cshtml`, `Views/Dashboard/Index.cshtml`, the same site CSS, and shared module pages. This creates consistent typography, colors, cards, buttons, tables, and responsive navigation, but several role-specific labels and menu controls do not match server permissions.

## Actual dashboard and navigation structure

| Area | Actual implementation | Role/access evidence |
|---|---|---|
| Dashboard | `Views/Dashboard/Index.cshtml`; one shared Dashboard controller action | Admin, Librarian, Staff (`DashboardController.cs:11`) |
| Main layout/sidebar/header/footer | `Views/Shared/_Layout.cshtml`; responsive controls in `wwwroot/js/site.js` and `wwwroot/css/site.css` | Shared by authenticated MVC routes (`Views/_ViewStart.cshtml`) |
| Catalog | `Views/Books/{Index,Create,Edit,Details,Delete,_BookForm}.cshtml`; copies are embedded in Book Details | Controller allows Admin/Librarian/Staff; delete/withdraw POST restrict Admin/Librarian |
| Authors | `Views/Authors/{Index,Create,Edit,Details,Delete,_AuthorForm}.cshtml` | Admin/Librarian/Staff read/create/edit; delete POST Admin/Librarian |
| Categories | `Views/Categories/{Index,Create,Edit,Delete,_CategoryForm}.cshtml`; no Details page/action | Admin/Librarian/Staff read/create/edit; delete POST Admin/Librarian |
| Members | `Views/Roles/Members/{Index,Create,Edit,Details,Delete,_MemberForm}.cshtml` (served by `MembersController`) | Admin/Librarian/Staff; delete GET/POST Admin/Librarian |
| Borrowings / returns | `Views/Borrowings/{Index,Create,Details}.cshtml`; return is a form on Details | Admin/Librarian/Staff |
| Reservations | `Views/Reservations/{Index,Create,Details}.cshtml` | Admin/Librarian/Staff; Approve/Reject Admin-only |
| Fines / payments | `Views/Fines/{Index,Details,Pay}.cshtml` | Admin/Librarian/Staff |
| Reports | `Views/Reports/{Index,AvailableBooks,Borrowings,Fines,Members,Overdue,Payments,PopularBooks,Returns}.cshtml` | Admin/Librarian only; sidebar link currently shown to Staff |
| Users | `Views/Users/{Index,Create,Edit,_UserCreateForm}.cshtml` | Admin-only controller and sidebar menu |
| Roles | `Views/Roles/Index.cshtml` | Admin-only controller and sidebar menu |
| System/Telegram settings | `Views/SystemSettings/Index.cshtml`, `_TelegramSettings.cshtml` | Admin-only controller and sidebar menu; Telegram is a section, not a separate route |
| Shared partials | `Views/Shared/_Pagination.cshtml`, `_ValidationScriptsPartial.cshtml`; `Views/_ViewStart.cshtml` | Common pages |

## Findings

### C-01 — Shared Admin/Staff dashboards trade role consistency for workflow fit

- **Type:** UI/UX improvement; missing role-specific overview.
- **Module / page:** Dashboard and shell.
- **Razor view:** `Views/Dashboard/Index.cshtml`.
- **Layout:** `Views/Shared/_Layout.cshtml`.
- **Controller / route:** `DashboardController.Index`.
- **Problem:** Both roles see the same general library KPIs and charts; no distinct Staff landing page/content is present.
- **Evidence:** Shared controller authorization at `Controllers/DashboardController.cs:11`; common view returned at line 82.
- **Severity:** Medium.
- **Recommended solution:** Retain shared design tokens/components; introduce role-tailored panels only after approved workflow requirements exist.
- **Code modification required:** Optional/Yes if approved.
- **Potential effect on existing functionality:** Changes role-specific dashboard content, not module routes if scoped correctly.

### C-02 — Reports is the principal mismatch between sidebar visibility and role access

- **Type:** Confirmed navigation authorization visibility bug.
- **Module / page:** Shared sidebar and Dashboard Fine Payments KPI.
- **Razor view:** `Views/Shared/_Layout.cshtml`, `Views/Dashboard/Index.cshtml`.
- **Layout:** `Views/Shared/_Layout.cshtml`.
- **Controller / route:** `ReportsController`.
- **Problem:** Staff sees Reports in the sidebar and the Dashboard Fine Payments card, but the controller permits only Admin and Librarian. Admin has correct visibility and access.
- **Evidence:** Sidebar link at `Views/Shared/_Layout.cshtml:58`; Admin-only grouping starts at line 59. Fine Payments card links to `Reports/Payments` at `Views/Dashboard/Index.cshtml:20`; Reports controller role attribute at `Controllers/ReportsController.cs:10`.
- **Severity:** Medium.
- **Recommended solution:** Make the sidebar conditional on the same roles as Reports and hide or, if approved, retarget the Staff Fine Payments card to the existing authorized Fines index; do not remove server authorization.
- **Code modification required:** Yes.
- **Potential effect on existing functionality:** Hiding/retargeting Staff links removes dead ends; changing roles would expand report data exposure.

### C-03 — The shared shell identifies Admin users as Staff workspace users

- **Type:** Confirmed UI labeling inconsistency.
- **Module / page:** Sidebar/footer.
- **Razor view:** `Views/Shared/_Layout.cshtml`.
- **Layout:** `Views/Shared/_Layout.cshtml`.
- **Controller / route:** All authenticated pages.
- **Problem:** “Staff Workspace” copy is rendered for every authenticated role, including Admin and Librarian.
- **Evidence:** Unconditional sidebar/footer labels at lines 70 and 134.
- **Severity:** Low.
- **Recommended solution:** Use neutral shared wording or role-aware text.
- **Code modification required:** Yes.
- **Potential effect on existing functionality:** Text-only.

### C-04 — Delete affordances are inconsistent between similar management pages

- **Type:** Confirmed UI/authorization visibility mismatch.
- **Module / page:** Authors, Categories, Books, Members.
- **Razor view:** `Views/Authors/Index.cshtml`, `Views/Authors/Details.cshtml`, `Views/Authors/Delete.cshtml`, `Views/Categories/Index.cshtml`, `Views/Categories/Delete.cshtml`, `Views/Books/Index.cshtml`, `Views/Books/Delete.cshtml`, `Views/Roles/Members/Index.cshtml`, `Views/Roles/Members/Delete.cshtml`.
- **Layout:** `Views/Shared/_Layout.cshtml`.
- **Controller / route:** Authors, Categories, Books, Members `Delete` actions.
- **Problem:** Staff sees Author/Category delete links and can reach their GET confirmation views, but cannot submit protected delete POSTs. Books/Members hide their list buttons for Staff; Member GET is also role-gated. Book GET confirmation remains directly reachable by Staff even though its list link is hidden.
- **Evidence:** Unconditional links in Author/Category views; role checks on Book/Member list views; delete POST attributes on the matching controllers. Relevant paths/lines are detailed in `Staff_Dashboard_Frontend_Audit.md` and `Frontend_Authorization_Audit.md`.
- **Severity:** Medium.
- **Recommended solution:** Apply consistent role-aware rendering and align all delete-confirmation GET actions with existing Admin/Librarian POST policy; keep existing write authorization intact.
- **Code modification required:** Yes.
- **Potential effect on existing functionality:** No intended change to which roles can delete; reduces dead-end confirmation screens.

### C-05 — Common visual design is consistent, but localization is not

- **Type:** Confirmed UI consistency issue.
- **Module / page:** Author, Category, Member, Reservation details and forms.
- **Razor view:** `Views/Authors/{Create,Edit,Delete,Details}.cshtml`, `Views/Categories/{Create,Edit,Delete}.cshtml`, `Views/Roles/Members/{Create,Edit,Delete}.cshtml`, `Views/Reservations/Details.cshtml` (full details in A-06/S-04).
- **Layout:** `Views/Shared/_Layout.cshtml`.
- **Controller / route:** Authors, Categories, Members, Reservations.
- **Problem:** Most of the dashboard uses the common typography/palette/components, but several whole-page labels remain hardcoded English instead of the resource localizer used elsewhere.
- **Evidence:** The affected views contain literal titles and labels while the shell sets the document language from current culture (`_Layout.cshtml:14`).
- **Severity:** Medium for Khmer; Low otherwise.
- **Recommended solution:** Convert visible strings to the existing shared resource system and review Khmer line wrapping.
- **Code modification required:** Yes.
- **Potential effect on existing functionality:** Text-only; no route or permission effect.

### C-06 — Navigation grouping is broadly aligned with existing modules

- **Type:** Verified positive observation; no confirmed broken route beyond C-02.
- **Module / page:** Sidebar, topbar and settings navigation.
- **Razor view:** `Views/Shared/_Layout.cshtml`, `Views/SystemSettings/Index.cshtml`.
- **Layout:** `Views/Shared/_Layout.cshtml`.
- **Controller / route:** Dashboard, Books, Categories, Authors, Members, Borrowings, Reservations, Fines, Reports, Users, Roles, SystemSettings.
- **Problem:** None confirmed in the statically reviewed route mappings. Book Copies are handled within Books/Details; payment history is in Fine Details and Reports/Payments; Telegram settings are a section of System Settings. No nonexistent standalone links were invented or reported as broken.
- **Evidence:** Sidebar targets correspond to controllers/actions in `_Layout.cshtml:47-64`; settings section anchors correspond to IDs in `Views/SystemSettings/Index.cshtml:17-24,29,47,61,70,80,93`.
- **Severity:** Low (informational).
- **Recommended solution:** Keep this grouping; label the reservation bell as a reservation shortcut or add a real notification count only if a notification feature is approved.
- **Code modification required:** No for current route structure; optional for a future notification feature.
- **Potential effect on existing functionality:** No change recommended.

## Visual consistency summary

- **Consistent:** shared navy/blue palette, Bootstrap Icons, metric/card/table patterns, button styles, page titles, shared layout, and responsive sidebar behavior.
- **Different by responsibility:** Users/Roles/Settings are Admin-only; circulation/catalog/member work is shared; Reports are Admin/Librarian-only by controller policy.
- **Needs improvement:** role-aware Reports visibility; Admin footer wording; delete affordance consistency; localization; and an approved Staff workflow dashboard.