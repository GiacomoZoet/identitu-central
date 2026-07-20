# Search visitors & clients by name or code — Design

**Date:** 2026-06-29
**Status:** Approved

## Summary

Add the ability to search by name or code (DNI) in two places:

1. **Dashboard "Visitantes" table** (`Identitu.Dashboard`) — a search box that
   re-queries the server, filtering visitor activity for the selected date range.
2. **Master client directory** (`Identitu.Central`) — a `GET /api/clients?q=`
   endpoint for API / sync consumers.

Both are server-backed. Matching is **case-insensitive "contains"** across first
name, surname, and code.

## Decisions

- **Search location:** Both the dashboard and a backend `/api/clients` endpoint.
- **Dashboard behavior:** Server-backed re-query (not client-side filtering of the
  already-loaded list), so it scales if a date range returns a large result set.
- **Match rule:** Substring (`contains`), case-insensitive, matching first name OR
  surname OR code. E.g. `fern` matches `FERNANDEZ`; `0000` matches DNI `00000000T`.
- **No schema changes.** The MySQL schema is pre-existing and not EF-managed. The
  default `*_ci` collations make `LIKE %q%` case-insensitive at the DB level, and
  EF Core's `string.Contains` escapes `%`/`_` so user input cannot inject wildcards.

## Backend — `Identitu.Central`

### 1. Dashboard visitor search

Powers the Visitantes table, which is derived from `control_static` access events
grouped by `code` within a date range.

- `StatsService.GetVisitorsAsync(DateTime from, DateTime to, string? sala, string? q)`
  — add the `string? q` parameter. When `q` is non-blank, filter `control_static`
  rows where `Name`, `Surname`, or `Code` contains `q` **before** the `GroupBy`, so
  `EntryCount` / `FirstSeen` / `LastSeen` reflect only matched rows. Blank/whitespace
  `q` applies no filter (current behavior preserved).
- `StatsController` `GET /api/stats/visitors?from=&to=&sala=&q=` — add
  `[FromQuery] string? q` and pass it through. Existing `from`/`to` validation
  unchanged.

### 2. Master client search

For API / sync consumers querying the `clients` master table.

- `ClientService.SearchAsync(string q)` — returns clients where `Name`, `LastName`,
  or `Code` contains `q` AND not deleted (`Deleted == Client.NotDeletedSentinel`),
  capped at **200** results. Returns `List<ClientDto>` via `ClientDto.From`.
- `ClientsController` `GET /api/clients?q=` — new `[HttpGet]` index action on the
  base `api/clients` route. Distinct from the existing `[HttpGet("{code}")]`.
  Blank/whitespace `q` → return an **empty list** (do not dump the whole table).

## Frontend — `Identitu.Dashboard`

- `DashboardView.vue` — split the current combined `load()` into `loadEntries()`
  and `loadVisitors()` so a search re-queries visitors only (entries are unaffected).
- Add a search `<input>` in the Visitantes panel header, bound to a `q` ref,
  **debounced ~300ms**. On change it calls `loadVisitors()` with `q` appended to the
  query params. The active date range and `sala` filters continue to apply.
- `q` is preserved across `Aplicar` / date-range / sala changes (the same
  `loadVisitors()` reads the current `q`).
- The existing `VisitorsTable` empty state ("No hay visitantes en este rango.")
  covers the "no matches" case; no new empty-state copy required.

## Edge cases

- Blank/whitespace `q`: visitors endpoint = no filter; clients endpoint = empty list.
- LIKE metacharacters (`%`, `_`) in `q`: handled safely by EF Core parameterization
  and escaping — treated as literals.
- Result cap on `/api/clients?q=` (200) prevents oversized payloads on broad queries.

## Testing

- **xUnit (`Identitu.Central.Tests`):**
  - `GetVisitorsAsync` with `q`: matches by name, by surname, by code;
    case-insensitive; blank `q` returns all; counts reflect only matched rows.
  - `SearchAsync`: matches name/surname/code; excludes deleted; blank `q` returns
    empty; respects the 200 cap.
- **vitest (`Identitu.Dashboard`):**
  - Typing in the search box debounces and re-fetches visitors with `q` in the
    request; clearing it re-fetches without `q`.
