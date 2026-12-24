# Frontend Improvement Plan

## Prioritized backlog

This plan is based on the source audit only. No application code, database, route policy, or design system was changed. Resolve confirmed defects before optional enhancements; retain current server-side authorization and do not introduce unapproved routes.

### P1 — Fix functional and role-navigation mismatches

#### P1.1 Preserve unpaid fine filters through pagination

- **Finding:** Confirmed functional bug (see `Frontend_Functionality_Audit.md`, F-01).
- **Module / page:** Fines Index and Reports/Fines.
- **Razor view:** `Views/Fines/Index.cshtml`, `Views/Reports/Fines.cshtml`, `Views/Shared/_Pagination.cshtml`.
- **Layout:** `Views/Shared/_Layout.cshtml`.
- **Controller / route:** `FinesController.Index`, `ReportsController.Fines`.
- **Problem / evidence:** Both actions apply `unpaid`, while the pager routes page/search/category/date only; a filtered page transition drops the condition (`PageLinkViewModel` has no unpaid field).
- **Severity:** Medium.
- **Recommended solution:** Preserve the filter in generated Prev/Next links for both lists; test both filtered and unfiltered routes with more than one page.
- **Code modification required:** Yes.
- **Potential effect on existing functionality:** Should retain the selected subset; verify default/all-fines navigation remains unchanged.

#### P1.2 Align Staff Reports menu visibility with server authorization

- **Finding:** Confirmed broken Staff navigation (see Staff report S-01 and Authorization report Z-01).
- **Module / page:** Shared sidebar and Dashboard Fine Payments KPI.
- **Razor view:** `Views/Shared/_Layout.cshtml`, `Views/Dashboard/Index.cshtml`.
- **Layout:** `Views/Shared/_Layout.cshtml`.
- **Controller / route:** `ReportsController`.
- **Problem / evidence:** The sidebar link is always rendered and Dashboard Fine Payments points to `Reports/Payments`, but the controller accepts Admin/Librarian only (`_Layout.cshtml:58`, `Views/Dashboard/Index.cshtml:20`, `ReportsController.cs:10`).
- **Severity:** Medium.
- **Recommended solution:** Render the Reports menu link for Admin/Librarian only; for Staff, hide the Fine Payments link or point it to the existing authorized Fines index only if approved. Preserve the Reports controller gate.
- **Code modification required:** Yes.
- **Potential effect on existing functionality:** Hides/retargets unusable Staff entry points; no access rule change.

#### P1.3 Make delete affordances and confirmation routes consistent

- **Finding:** Confirmed Staff-facing UI mismatch (see Authorization report Z-02).
- **Module / page:** Authors, Categories, Books, Members delete flows.
- **Razor view:** `Views/Authors/{Index,Details,Delete}.cshtml`, `Views/Categories/{Index,Delete}.cshtml`, `Views/Books/{Index,Delete}.cshtml`, `Views/Roles/Members/{Index,Delete}.cshtml`.
- **Layout:** `Views/Shared/_Layout.cshtml`.
- **Controller / route:** Corresponding controller `Delete` GET/POST actions.
- **Problem / evidence:** Staff sees Author/Category delete controls that fail at the protected POST; Book confirmation GET is directly reachable despite hidden list action; Member is already consistently protected.
- **Severity:** Medium for UX; low security impact because destructive POSTs are protected.
- **Recommended solution:** Hide controls for non-Admin/Librarian users and add matching role checks to confirmation GETs without relaxing existing POST checks.
- **Code modification required:** Yes.
- **Potential effect on existing functionality:** Removes dead-end confirmations; Admin/Librarian delete flow remains.

### P2 — Improve cross-role clarity and localized usability

#### P2.1 Localize Author, Category, Member, and Reservation detail/form copy

- **Finding:** Confirmed UI inconsistency (see A-06/S-04).
- **Module / page:** Author, Category, Member, Reservation Details.
- **Razor view:** `Views/Authors/{Create,Edit,Delete,Details}.cshtml`, `Views/Categories/{Create,Edit,Delete}.cshtml`, `Views/Roles/Members/{Create,Edit,Delete}.cshtml`, `Views/Reservations/Details.cshtml`.
- **Layout:** `Views/Shared/_Layout.cshtml`.
- **Controller / route:** Corresponding management actions.
- **Problem / evidence:** Literal English strings bypass the `T` resources and current-culture language behavior.
- **Severity:** Medium for Khmer; Low otherwise.
- **Recommended solution:** Move copy into existing resources, then verify all affected pages in English and Khmer, including long labels at mobile widths.
- **Code modification required:** Yes (views/resources).
- **Potential effect on existing functionality:** Text-only; no form names/routes should change.

#### P2.2 Correct role-specific workspace branding

- **Finding:** Confirmed labeling bug (see Admin report A-02 / Comparison C-03).
- **Module / page:** Shared authenticated sidebar/footer.
- **Razor view:** `Views/Shared/_Layout.cshtml`.
- **Layout:** `Views/Shared/_Layout.cshtml`.
- **Controller / route:** All authenticated routes.
- **Problem / evidence:** Staff Workspace text is displayed for Admin and Librarian as well as Staff (`_Layout.cshtml:70,134`).
- **Severity:** Low.
- **Recommended solution:** Use neutral copy or a role-aware localized label.
- **Code modification required:** Yes.
- **Potential effect on existing functionality:** Text-only.

#### P2.3 Give the mobile profile control an accessible name

- **Finding:** Confirmed responsive accessibility issue (see `Frontend_Responsive_Audit.md`, R-01).
- **Module / page:** Topbar profile dropdown at mobile widths.
- **Razor view:** `Views/Shared/_Layout.cshtml`.
- **Layout:** `Views/Shared/_Layout.cshtml`.
- **Controller / route:** All authenticated routes.
- **Problem / evidence:** Profile text is `display:none` below 576px and the dropdown button has no explicit accessible label (`site.css:197-204`, `_Layout.cshtml:91-95`).
- **Severity:** Medium for screen-reader usability.
- **Recommended solution:** Add localized accessible text naming the account menu while keeping the compact visual header.
- **Code modification required:** Yes.
- **Potential effect on existing functionality:** Accessibility-only.

### P3 — Optional usability and resilience enhancements

#### P3.1 Improve dashboard KPI destinations

- **Finding:** UI/UX enhancement (see A-03/F-04/S-05).
- **Module / page:** Dashboard metric cards.
- **Razor view:** `Views/Dashboard/Index.cshtml`.
- **Layout:** `Views/Shared/_Layout.cshtml`.
- **Controller / route:** Books, Borrowings, Reservations index actions.
- **Problem / evidence:** Book Copies, Overdue Books, and Pending Reservations cards open broader list views without metric filters.
- **Severity:** Low.
- **Recommended solution:** Clarify cards as module shortcuts or implement only approved, supported filters; do not invent an MVC copy-list route.
- **Code modification required:** Optional.
- **Potential effect on existing functionality:** Card navigation/query strings only.

#### P3.2 Add chart resilience/fallback

- **Finding:** Conditional reliability enhancement (see A-04/R-03).
- **Module / page:** Dashboard charts.
- **Razor view:** `Views/Dashboard/Index.cshtml`.
- **Layout:** `Views/Shared/_Layout.cshtml`.
- **Controller / route:** `DashboardController.Index`.
- **Problem / evidence:** Chart.js is CDN-loaded and chart initialization silently returns if unavailable (`Index.cshtml:70-76`).
- **Severity:** Medium conditional; prioritize if deployments restrict external CDNs.
- **Recommended solution:** Use a local pinned asset or meaningful accessible table/fallback state.
- **Code modification required:** Yes if selected.
- **Potential effect on existing functionality:** Chart asset delivery/rendering; validate charts against existing view-model data.

#### P3.3 Consider Staff workflow panels, notification meaning, and breadcrumbs

- **Finding:** Optional enhancement, not confirmed missing implementation relative to existing routes.
- **Module / page:** Staff dashboard and shared shell.
- **Razor view:** `Views/Dashboard/Index.cshtml`, `Views/Shared/_Layout.cshtml`.
- **Layout:** `Views/Shared/_Layout.cshtml`.
- **Controller / route:** Dashboard and Reservations.
- **Problem / evidence:** Shared dashboard has no daily Staff workflow panel; bell icon links to Reservations without a count; no breadcrumb component was found.
- **Severity:** Low to Medium depending on approved requirements.
- **Recommended solution:** Confirm user needs before adding content or notification behavior; preserve existing reservation route and do not create fake counts.
- **Code modification required:** Optional; only after approval.
- **Potential effect on existing functionality:** Could add dashboard content or navigation; should not alter operational routes.

## Recommended implementation order

1. Correct the two confirmed behavioral/visibility issues: unpaid-filter pagination and Reports link visibility.
2. Align delete controls and confirmation GET roles without changing destructive POST policy.
3. Address localization and mobile profile accessibility.
4. Consider dashboard link specificity, chart fallback, breadcrumbs, and Staff-specific workflow content only after product approval.

## Approval boundary

The audit task made no application changes. Implementation of any listed code change should wait for user approval, especially dashboard role-specific behavior and any proposed access expansion.