# Identitu Dashboard — Visual System & Theming

**Date:** 2026-06-25
**Status:** Approved (design)

## Problem

The Vue owner dashboard (`Identitu.Dashboard`) is functional but unstyled — `App.vue`
is just `<RouterView />`, there is no global stylesheet, and views/components use
minimal scoped CSS with hardcoded colors. This product ships to clients who own the
casinos (Salas), so it must look professional, sleek, and not generic/"AI-looking".

Two concrete requirements:

1. A polished, professional visual system with **light and dark mode**.
2. The Visitors table currently renders **every row at once** (~3k for large date
   ranges), which is slow and unusable. It must show no more than ~100 at a time.

## Chosen Direction

**Modern SaaS analytics** aesthetic: bright, clean, fintech-style. Light/light-gray
card surfaces, rounded corners, subtle shadows, an indigo/violet accent, and a row of
KPI stat tiles at the top of the dashboard.

**Default theme:** follow OS `prefers-color-scheme`; fall back to **light** when
unknown. Both themes available via a header toggle; the user's explicit choice is
persisted in `localStorage`.

## Scope

### In scope (frontend only — `Identitu.Dashboard/src`)
- A token-based design system (CSS custom properties).
- Light/dark theming with a `useTheme` composable and header toggle.
- App shell / top bar, restyled Dashboard, Login, and the two tables.
- KPI stat tiles derived from already-fetched data (no new API).
- Client-side pagination for the Visitors table (100/page).

### Explicitly NOT in scope
- **No backend / API changes.** No new endpoints.
- **No EF migrations** — the MySQL schema pre-exists and is not EF-managed.
- Entries pagination stays server-side exactly as it is today (`pageSize=50`).
- No new dependencies / chart libraries; KPI tiles are simple computed values.

## Design

### 1. Design tokens
Single source of truth as CSS custom properties:
- `:root` defines the **light** palette + shared tokens (spacing scale, radius,
  shadows, font stack, type scale, transitions).
- `[data-theme="dark"]` overrides color tokens only.
- Token groups: surface/background, text (primary/muted), border, accent
  (+ hover/active), success/danger, shadow.
- Numeric/count cells use `font-variant-numeric: tabular-nums`.
- Visible `:focus-visible` ring on interactive elements for accessibility.

A global stylesheet (e.g. `src/assets/main.css`) holds tokens + base/reset styles and
is imported once in `main.ts`. Components reference tokens; **no hardcoded colors**
remain in components (existing `#ddd`, `#b00020`, `#555` get replaced).

### 2. Theme system
`src/composables/useTheme.ts` (composable; small enough not to need a store):
- On init: read `localStorage['identitu-theme']`; if absent, use
  `window.matchMedia('(prefers-color-scheme: dark)')`; default light.
- Applies the resolved theme by setting `data-theme` on `<html>`
  (`document.documentElement`).
- Exposes current theme + a `toggle()` that flips and persists the explicit choice.
- A sun/moon toggle button lives in the app top bar.

### 3. Layout & components
- **App shell / top bar** — brand ("Identitu"), theme toggle, and (on the dashboard)
  sign-out. Shared header styling. Sign-out stays on the dashboard.
- **DashboardView**
  - **KPI stat tiles** row: Total visitors, Entries in range (`total`), # Salas,
    and a fourth derived metric (e.g. busiest sala or peak — computed from fetched
    data; if not cleanly derivable, use "Avg entries/visitor"). Tiles are pure
    computed values, no new fetch.
  - Filter bar (From / To / Sala / Apply) restyled as a card/toolbar.
  - Two table cards: Visitors and Entries, each with header + count.
  - Loading and empty states for the tables/sections.
- **EntriesTable / VisitorsTable** — card-framed tables: sticky header, zebra +
  hover rows, right-aligned numeric columns, empty state.
- **VisitorsTable client pagination** — the table (or dashboard) slices the full
  visitors array to 100/page and renders a pager identical in UX to the Entries
  pager. Decision: keep the full array in the parent and pass the current slice +
  pager state, OR let `VisitorsTable` own an internal `page` ref over its `items`
  prop. Implementation will use **internal pagination inside `VisitorsTable`** so the
  Dashboard keeps passing the full `items` and the component caps rendering at 100.
- **LoginView** — centered auth card matching the new system; replace hardcoded
  colors with tokens; keep the existing first-login/set-password flow untouched.

### 4. Behavior preserved
- Entries server pagination, auth flow, routing, and all API calls are unchanged.

## Testing
- Existing tests stay green: `EntriesTable.test.ts`, `stores/auth.test.ts`.
- Add `VisitorsTable.test.ts`: with >100 items, renders exactly 100 rows; pager
  advances to show the next slice; pager disabled at bounds.
- Add `useTheme` test: persists explicit choice to `localStorage`; falls back to
  system preference when none stored.

## Success criteria
- Login + Dashboard look polished and professional in both light and dark mode.
- Theme toggle works, respects system preference on first load, and persists.
- Selecting a large date range never renders more than 100 visitor rows at once;
  the page stays responsive.
- No backend, API, or migration changes. All tests pass.
