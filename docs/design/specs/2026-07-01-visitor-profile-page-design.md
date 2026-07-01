# Visitor profile page — Design

**Date:** 2026-07-01
**Status:** Approved

## Summary

Add a per-person profile page to the owner dashboard. Clicking a name in either
the **Visitantes** or **Entradas** panel navigates to `/visitors/:code`, which
shows:

- Identity details (name, DNI/code, date of birth, email, phone).
- All-time totals: total entries, distinct salas visited, first/last seen.
- A breakdown of entry counts **per sala**.
- The person's full entry history, timestamped to the second, paginated
  newest-first.

The profile is always **all-time** — independent of whatever date range is
selected on the main dashboard.

## Context

- `Client` (table `clients`) is the master person record, keyed by a unique
  `Code` (DNI). Fields: `Id, Code, DocumentType, Name, LastName, DateOfBirth,
  Comments, Email, Phone, Code2, Document2Type, CreatedBy, Created, Modified,
  Deleted`.
- `ControlStatic` (table `controlstatics`) is the entry/check-in log. Fields
  include `Fecha` (full timestamp, second precision), `Code`, `Evento` (the
  sala — a free-text string set to the sala id; there is no separate Sala
  table), `Name`, `Surname`, `Tipo`, `TipoDocumento`. Linked to `Client` only
  by a shared `Code` string — no FK constraint.
- **Not every code in `controlstatics` has a matching `Client` row.** People
  can appear in the entry log without ever being registered (see the
  "usuario NO registrado" case in historical data). The profile must work for
  both.
- `StatsService.GetVisitorsAsync` already has a "dominant spelling" trick for
  picking a display name when the same code shows up under slightly different
  name/surname spellings across scans (OCR noise). Reuse it for the profile
  header when falling back to entry-log data.
- `StatsController` already requires the `Owner` policy on all `/api/stats/*`
  routes; the new endpoints join that group.
- No schema changes — the MySQL schema pre-exists and is not EF-managed.

## Backend — `Identitu.Central`

### New DTO — `VisitorProfileDto`

```csharp
public class VisitorProfileDto
{
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public string Surname { get; set; } = "";
    public string DocumentType { get; set; } = "";
    public DateOnly? DateOfBirth { get; set; }   // null when unregistered
    public string Email { get; set; } = "";
    public string Phone { get; set; } = "";
    public int TotalEntries { get; set; }
    public DateTime FirstSeen { get; set; }
    public DateTime LastSeen { get; set; }
    public List<SalaCountDto> BySala { get; set; } = new();
}

public class SalaCountDto
{
    public string Sala { get; set; } = "";
    public int Count { get; set; }
}
```

### `StatsService`

- `GetVisitorProfileAsync(string code)`:
  1. Query `ControlStatics.Where(c => c.Code == code)`. If no rows, return
     `null` (controller maps to 404).
  2. Compute `TotalEntries` (count), `FirstSeen`/`LastSeen` (min/max `Fecha`),
     and `BySala` via `GroupBy(c => c.Evento)` → `{ Sala, Count }`, ordered by
     `Count` desc.
  3. Compute the display name using the same dominant-spelling grouping as
     `GetVisitorsAsync` (group by `Name`+`Surname` spelling, keep the most
     frequent, tie-break by completeness then ordinal).
  4. Call `ClientService.GetByCodeAsync(code)`. If found, prefer the `Client`
     row's `Name`/`LastName`/`DocumentType`/`DateOfBirth`/`Email`/`Phone` for
     the header (registered data is more trustworthy than scanner OCR). If
     not found, use the dominant-spelling name from step 3 and leave
     `DocumentType`/`DateOfBirth`/`Email`/`Phone` blank/null.
- `GetEntriesByCodeAsync(string code, int page, int pageSize)`: same
  pagination/shape as the existing `GetEntriesAsync` (default `pageSize=50`,
  capped at 200), but `Where(c => c.Code == code)` instead of a date-range
  filter, ordered by `Fecha desc`. Returns the existing `EntriesPage` /
  `EntryDto`.

### `StatsController`

- `GET /api/stats/visitors/{code}` → `VisitorProfileDto`, or
  `404 { Error: "NOT_FOUND", Message: "No entries found for this code." }`
  when `GetVisitorProfileAsync` returns null.
- `GET /api/stats/visitors/{code}/entries?page=&pageSize=` → `EntriesPage`.
  Same `page`/`pageSize` defaults and validation as `GET /api/stats/entries`.

Both require the existing `Owner` policy already applied to the controller.

## Frontend — `Identitu.Dashboard`

### Routing

- `router/index.ts`: add
  `{ path: '/visitors/:code', name: 'visitor-profile', component: VisitorProfileView, meta: { requiresAuth: true } }`.

### Clickable names

- `VisitorsTable.vue`: the name cell becomes
  `<router-link :to="{ name: 'visitor-profile', params: { code: v.code } }">{{ v.name }} {{ v.surname }}</router-link>`.
- `EntriesTable.vue`: same treatment on its name cell, using `e.code`.

### `VisitorProfileView.vue` (new)

- On mount, reads `code` from the route params, then in parallel:
  `GET /api/stats/visitors/{code}` and
  `GET /api/stats/visitors/{code}/entries?page=1&pageSize=50`.
- If the profile call 404s, renders an empty state: "Visitante no encontrado."
  with a link back to the dashboard.
- Layout (reuses existing design-system classes — `.card`, `.kpi`, `.panel`,
  `.data-table`, `.pager`, `.btn`, `.badge`):
  - Back link (`← Volver`) to `/`.
  - Header `.card`: name + code as title; DOB, email, phone, document type as
    a definition list. Blank fields render as `—` (covers unregistered
    visitors).
  - KPI row (reusing `.kpi` tiles): Total entradas, Salas visitadas (count of
    `BySala` entries), Primera visita, Última visita.
  - "Entradas por sala" panel: a simple two-column table (`Sala`, `Entradas`)
    from `BySala`, already sorted by count desc.
  - "Historial" panel: `EntriesTable` fed by the paginated entries response,
    plus the same pager pattern (Anterior/Siguiente) used in `DashboardView`.
    Timestamps use the existing `toLocaleString('es-ES')` formatting, which
    already includes seconds.

## Edge cases

- **Unregistered code** (in `controlstatics`, no `Client` row): profile still
  renders, using entry-log-derived name; DOB/email/phone/document type show
  as `—`.
- **Unknown code** (not in `controlstatics` at all): `404`, empty state.
- **Sala names**: `Evento` is free text; no normalization beyond what already
  exists for `GET /api/stats/salas`. Sala counts are grouped on the raw
  string, consistent with how the rest of the dashboard treats salas.
- **Large history**: entries are server-paginated (same cap as the existing
  entries endpoint), so a very frequent visitor doesn't blow up the response.

## Testing

- **xUnit (`Identitu.Central.Tests`):**
  - `GetVisitorProfileAsync`: totals, `BySala` grouping/ordering, identity
    merged from `Client` when present, fallback to entry-log dominant
    spelling when absent, `null` for a code with zero rows.
  - `GetEntriesByCodeAsync`: filters by code only (ignores other codes),
    orders newest-first, pagination (`total`/`page`/`pageSize`), pageSize cap.
  - Controller: 404 mapping when the service returns null.
- **vitest (`Identitu.Dashboard`):**
  - `VisitorProfileView`: renders header/KPIs/sala breakdown/entries from
    mocked API responses; renders the not-found state on a 404.
  - `VisitorsTable` / `EntriesTable`: name cell links to
    `/visitors/:code` with the row's code.

## Out of scope (YAGNI for now)

- Editing client details from the profile page (read-only for now).
- Filtering the profile's own entry history by sala or date range.
- Charts/visualizations of the per-sala breakdown (plain table is enough).
- Merging/deduplicating a person's multiple name spellings into the `Client`
  record itself — display-only fix, not a data cleanup.
