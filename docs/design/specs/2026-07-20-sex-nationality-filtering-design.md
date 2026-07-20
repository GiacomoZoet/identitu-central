# Filter by sex and nationality

**Date:** 2026-07-20

## Problem

The dashboard can narrow activity by date range and by sala, but not by who the
visitors are. Owners want to filter by sex and by nationality. Neither field
exists in the database today.

## Background

Two findings shaped the design.

`controlstatics.mrz_string` looked like a free source: MRZ encodes both sex and
nationality, so populated rows would yield both fields retroactively. It is
empty in every row of the dump. Not viable.

`clients` holds ~146 rows; `controlstatics` holds ~50k scan events. The visitor
list is built by grouping `controlstatics` by `code`, and `clients` is consulted
only for the profile page. So most visitors have no `clients` row, and wherever
the new fields live determines how many visitors are filterable.

## Decisions

**Fields live on `clients`.** Sex and nationality are intrinsic to a person, not
to a scan event, so one value per person is the correct model. The cost is that
visitors with no `clients` row are unfilterable.

**Nationality is ISO 3166-1 alpha-2** (`ES`, `RO`, `MA`), empty for unknown.
Free text would fragment into España/Espana/Spain — the same noise problem
`PickDominantSpelling` already exists to work around for names.

**Sex is `M` / `F` / `X`**, empty for unknown, following the ICAO MRZ convention
and the table's existing `DEFAULT ''` style.

**Filters apply everywhere `sala` does** — entries, visitors, KPIs, and the
overview charts — so a filter narrows the whole page and there is one mental
model rather than two.

**Population is manual, plus a one-off backfill.** Values are set through the
existing client create/update API. The backfill seeds `nationality = 'ES'` for
DNI/NIF holders.

Rejected: inferring sex from first names. Unreliable on data carrying OCR damage
(`ESCERIBANO`), and it writes guesses into a field users read as fact.

## Schema

Hand-written SQL at `db/2026-07-20-add-sex-nationality.sql`, run manually. This
repo's MySQL schema pre-exists and is not EF-managed; no EF migration is
generated.

```sql
ALTER TABLE `clients`
  ADD COLUMN `sex`         char(1) NOT NULL DEFAULT '' AFTER `date_of_birth`,
  ADD COLUMN `nationality` char(2) NOT NULL DEFAULT '' AFTER `sex`;

-- Backfill: DNI/NIF is a Spanish national ID. TIE and passport holders are
-- known non-Spanish but we cannot tell which country, so they stay blank.
UPDATE `clients` SET `nationality` = 'ES'
  WHERE `document_type` = 'DNI/NIF' AND `nationality` = '';

CREATE INDEX `idx_clients_sex`         ON `clients` (`sex`);
CREATE INDEX `idx_clients_nationality` ON `clients` (`nationality`);
```

`Client.cs` gains `Sex` and `Nationality`, mapped with `[Column]` like its
siblings. The indexes are no-ops at 146 rows and exist for when the table grows.

## Filtering

`StatsService` gets one private helper, so the filter cannot drift between
endpoints:

```csharp
private IQueryable<ControlStatic> ApplyFilters(
    IQueryable<ControlStatic> q, string? sala, string? sex, string? nationality)
```

It applies the existing sala predicate, then, when sex or nationality is
present, restricts by a subquery over `clients`:

```csharp
var codes = _db.Clients.Where(c => c.Deleted == Client.NotDeletedSentinel);
if (sex is not null)         codes = codes.Where(c => c.Sex == sex);
if (nationality is not null) codes = codes.Where(c => c.Nationality == nationality);
q = q.Where(e => codes.Select(c => c.Code).Contains(e.Code));
```

EF renders this as `WHERE code IN (SELECT code FROM clients WHERE …)` — one
round trip, and it still holds up if `clients` grows. Materializing the code
list in memory would work at 146 rows and quietly stop working later.

Called by `GetEntriesAsync`, `GetVisitorsAsync`, and `GetOverviewAsync`. Not
called by the visitor-profile paths: filtering one named person by their own sex
is meaningless.

## API

`GET /api/stats/entries`, `/visitors`, and `/overview` each gain `sex` and
`nationality` query parameters. Values are uppercased, then validated — sex must
be `M`, `F`, or `X`; nationality must be two ASCII letters. Anything else
returns `400 INVALID_FILTER`, matching the existing `INVALID_RANGE` shape.

The controller owns normalization and validation; `StatsService` assumes both
values arrive already uppercased and valid, or null. A parameter that is absent,
empty, or whitespace is normalized to null — it never means "match blanks",
which matters because the dashboard sends `sex=` for its "Todos" option.

Omitting a parameter filters nothing. Passing one returns only matches: visitors
with no `clients` row, or with a blank value, are excluded. There is
deliberately no "unknown" bucket filter — useful for finding records that need
data entry, but that is a data-quality feature, not this one.

New `GET /api/stats/nationalities` returns the distinct non-empty codes present
in the data, mirroring the existing `/api/stats/salas` endpoint, so the dropdown
only offers countries that actually occur.

## Client CRUD

`ClientDto`, `CreateClientRequest`, and `UpdateClientRequest` gain both fields.
`ClientService.CreateAsync` and `UpdateAsync` normalize and validate them with
the same rules as the filters.

There is no client-editing UI in the dashboard — the views are Login, Dashboard,
and VisitorProfile — so this stays API-only, and no full 249-country list is
needed in the front end.

## Dashboard

`dashboardFilters` gains `sex` and `nationality` refs, so the selections survive
navigating to a visitor profile and back, exactly like `sala`.

Two `<select>`s join Sala in the toolbar. Sex options are Todos / Hombre / Mujer
/ Otro. Nationality options come from `/api/stats/nationalities`, rendered
through a small `nationalities.ts` code-to-Spanish-name map (`ES` → España) that
falls back to the raw code for anything unmapped.

KPIs and charts already derive from the filtered responses, so they follow with
no additional work.

## Testing

`StatsServiceTests` — filter by each field; combined with sala; scan-only
visitors excluded when filtering; omitted parameters return everything;
soft-deleted clients never match.

`StatsControllerTests` — 400 on invalid values; lowercase `es` normalizes to
`ES`.

`ClientServiceTests` — both fields round-trip through create and update.

`DashboardView.test.ts` — both selects render; selections reach the request
query string; selections persist across remount.

## Docs

README and `docs/overview.html` / `docs/overview.es.html` document the new query
parameters and the `/api/stats/nationalities` endpoint.
