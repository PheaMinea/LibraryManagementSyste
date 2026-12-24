# Frontend Responsive Audit

## Scope and validation limits

Reviewed the Admin/Staff shell, dashboard, shared CSS/JavaScript, responsive table wrappers, dashboard cards/charts, forms, and settings navigation. The source contains responsive breakpoints at `991.98px` and `575.98px`, plus Bootstrap grid breakpoints. No browser automation, running app, screenshot, or database-backed content was available. Therefore the requested 1920, 1440, 1366, 1024, 768, 430, 390, and 375 pixel viewports were not visually rendered; findings below distinguish source evidence from runtime claims.

## Source-level behavior observed

- Desktop shell uses a fixed 260px sidebar and main-content offset; the topbar is sticky (`wwwroot/css/site.css:21-22,44,54`). Content has `min-width: 0` and a max-width to constrain layout (`site.css:44,79`).
- At widths up to 991.98px the sidebar slides off-canvas, main content loses its left offset, and a backdrop is shown when open (`site.css:178-196`). The layout provides a mobile toggle with `aria-controls`/`aria-expanded` (`Views/Shared/_Layout.cshtml:79-80`); `wwwroot/js/site.js:9-26` opens/closes it and handles Escape.
- At widths up to 575.98px the page heading stacks, content/card padding reduces, detail grids become one column, and metric cards/charts shrink (`site.css:197-229`). Dashboard metric columns use two columns at the narrowest Bootstrap size (`Views/Dashboard/Index.cshtml:12-20`).
- All management/report tables reviewed in Admin/Staff views are inside Bootstrap `.table-responsive` wrappers. Forms use Bootstrap grid/flex patterns. System Settings navigation uses an overflow-x scroll container (`wwwroot/css/admin-settings.css:3-5`).

## Findings

### R-01 — Mobile profile dropdown has no explicit accessible name when profile copy is hidden

- **Type:** Confirmed responsive accessibility issue.
- **Module / page:** Shared topbar on mobile.
- **Razor view:** `Views/Shared/_Layout.cshtml`.
- **Layout:** `Views/Shared/_Layout.cshtml`.
- **Controller / route:** All authenticated pages.
- **Problem:** At narrow widths the profile name/role text is hidden; the dropdown button has no explicit `aria-label`. The remaining avatar is an icon, so the control may be announced without a useful name by assistive technology.
- **Evidence:** Profile button contents at `_Layout.cshtml:91-95`; `.profile-copy { display: none; }` at `wwwroot/css/site.css:197-204`.
- **Severity:** Medium for screen-reader usability; Low for visual layout.
- **Recommended solution:** Add a localized accessible name such as “Account menu for [name]” or keep an equivalent visually-hidden name available at the mobile breakpoint.
- **Code modification required:** Yes.
- **Potential effect on existing functionality:** Accessibility-only; dropdown interaction remains unchanged.

### R-02 — Mobile profile role/name is visually removed from the header

- **Type:** UI/UX improvement.
- **Module / page:** Shared topbar at 375–575px.
- **Razor view:** `Views/Shared/_Layout.cshtml`.
- **Layout:** `Views/Shared/_Layout.cshtml`.
- **Controller / route:** All authenticated pages.
- **Problem:** The name and role are hidden entirely in the topbar under 575.98px; only the profile icon remains until the dropdown is opened. This is compact, but makes the current signed-in identity less discoverable on mobile.
- **Evidence:** `.profile-copy { display: none; }` and dropdown caret hidden in `wwwroot/css/site.css:197-204`; user and role are otherwise rendered at `_Layout.cshtml:94`.
- **Severity:** Low.
- **Recommended solution:** Consider preserving the role/name in the dropdown and adding an explicit accessible label; do not force long names into the narrow header.
- **Code modification required:** Optional.
- **Potential effect on existing functionality:** Visual/accessibility-only.

### R-03 — Chart canvases have no fallback when the external chart script is unavailable

- **Type:** Conditional responsive/reliability enhancement.
- **Module / page:** Dashboard charts at all viewport sizes.
- **Razor view:** `Views/Dashboard/Index.cshtml`.
- **Layout:** `Views/Shared/_Layout.cshtml`.
- **Controller / route:** `DashboardController.Index`.
- **Problem:** If Chart.js is blocked or unavailable, initialization exits silently, leaving empty chart areas at desktop and mobile sizes.
- **Evidence:** CDN import and early return at `Views/Dashboard/Index.cshtml:70-76`; chart areas have fixed responsive heights in `wwwroot/css/site.css:118-122,219-222`.
- **Severity:** Medium (conditional on external network availability).
- **Recommended solution:** Provide a local pinned dependency or a textual/table fallback with an accessible status message.
- **Code modification required:** Yes for a fallback/dependency change.
- **Potential effect on existing functionality:** Changes chart delivery/fallback only.

## Viewport-by-viewport source assessment

| Target width | Source-level assessment | Runtime status |
|---|---|---|
| 1920px | Fixed sidebar; content max-width constrains the main area; table wrappers remain available. | Not rendered |
| 1440px | Desktop sidebar and sticky header; standard content spacing. | Not rendered |
| 1366px | Same desktop breakpoint behavior; no source-level overlap identified. | Not rendered |
| 1024px | Above the 992px sidebar breakpoint; fixed sidebar remains, leaving a narrower main area. | Not rendered |
| 768px | Off-canvas sidebar; Bootstrap tablet grids and horizontal table wrappers apply. | Not rendered |
| 430/390/375px | Mobile header/padding rules and 2-column dashboard cards apply; profile text is hidden. | Not rendered |

No source-level evidence of a guaranteed content overlap or table overflow was found in the reviewed Admin/Staff views; this is not equivalent to a visual pass at the requested sizes. Long localized labels, long book/member names, currency values, and real table data should be verified in a browser before implementation sign-off.