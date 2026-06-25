# Owner Stats Dashboard — Design (MVP)

**Date:** 2026-06-25
**Status:** Approved for planning

## Purpose

Give casino owners a web dashboard to review access activity across all salas.
The MVP answers two questions for a chosen **date range**:

1. **Entries** — every access event in the range (when, who, which sala).
2. **Visitors** — the distinct people who entered in the range, and how often.

This is the foundation; richer analytics (charts, peak-times, demographics) build
on the same endpoints later.

## Context & constraints

- Existing system: one central ASP.NET Core (.NET 10) server, EF Core 9 + Pomelo
  (MySQL), JWT bearer auth. Salas authenticate with a per-sala API key (BCrypt-hashed,
  configured under `Salas:{salaId}`) → JWT carrying a `sala` claim.
- Access events live in the `controlstatics` table. Each row = one **granted** entry:
  - `fecha` = timestamp, `code`/`name`/`surname` = the visitor,
    `evento` = the sala id (set to `salaId` when no custom event is supplied),
    `tipo_documento`, `tipo`, etc.
  - **Only granted entries are logged today** — denied/unknown scans are not stored.
    The dashboard is therefore a "who got in" view. Capturing denials is out of scope.
- Owner identities already exist in the `users` table
  (`id, login, password, rol, isRememberUser, email, isTempPass, created_at,
  updated_at, nombre, code`). `rol = 1` = admin/owner, `rol = 2` = caja (cashier).
- The legacy `password` column is an **insecure, non-reproducible** scheme
  (8-byte DES-style ciphertext, e.g. `snw0/KiciB0=`; multiple users share the same
  value). It cannot be reused for verification.

## Decisions (locked during brainstorming)

| Topic | Decision |
|---|---|
| Tenancy | One shared DB. **All owners see all salas** — no per-owner scoping in MVP. |
| Owner identity | Existing `users` table; `rol = 1` = owner (the allowed rol is configurable). |
| Owner auth | **Reuse the existing `users.password` column** with **bcrypt** — no schema change. The DB pre-exists and is not EF-managed, so we add no columns/migrations. Owners set a password on first login (bootstrap), which overwrites the dead legacy value; a stored value is "usable" only if it's a bcrypt hash (starts with `$2`). |
| MVP product | Date range → entries list + visitors list. Charts/demographics later. |
| Stack & location | **Vue 3 + Vite + TypeScript** SPA in a new sibling folder `/Identitu.Dashboard` in this repo. |

## Architecture

```
Browser ─ Vue SPA (/Identitu.Dashboard)
        │  fetch('/api/...') + owner Bearer JWT
        ▼
Identitu.Central (.NET)
   AuthController  ── owner login / set-password ──► AuthService ─► users table
   StatsController ── entries / visitors / salas  ──► StatsService ─► controlstatics
```

Two JWT "audiences" coexist:
- **Sala tokens** (existing) carry a `sala` claim → authorize persona/entrada endpoints.
- **Owner tokens** (new) carry `role=owner` → authorize stats endpoints.

Authorization policies keep the two separate: stats endpoints require an owner token;
existing sala endpoints continue to require a sala token.

## Backend changes (`Identitu.Central`)

### Schema
- **No schema change.** The database pre-exists and is not EF-managed; auto-generated
  migrations are unsafe here (they try to re-create already-existing tables such as
  `fingers_sp`). Owner auth reuses the existing `users.password` column. A bcrypt hash
  is 60 chars and fits the existing `varchar(255)`. We treat a stored value as a usable
  credential only when it is a bcrypt hash (prefix `$2a$`/`$2b$`/`$2y$`); the legacy
  non-bcrypt values are treated as "no password set".

### Auth
- `POST /api/auth/owner/login` `{ login, password }`
  - Look up `users` where `login = ?` and `rol = <ownerRol>` (default 1, configurable).
  - If `password` is not a bcrypt hash (empty or legacy value) → respond `409 PASSWORD_NOT_SET` (client routes to set-password).
  - Verify with `BCrypt.Verify(password, user.Password)`; on success issue JWT with
    claims `sub=login`, `role=owner`. Reuse `JwtConfig`/secret + 8h expiry.
  - Failure → `401 INVALID_CREDENTIALS`.
- `POST /api/auth/owner/set-password` `{ login, newPassword }`
  - Allowed **only** when the user exists, `rol = <ownerRol>`, and the stored `password`
    is **not** already a bcrypt hash (one-time bootstrap over the legacy value). Hash with
    bcrypt, overwrite `password`, persist. Returns 204.
  - Rationale: legacy passwords can't be verified, so first-time owners need a way to
    establish a usable credential. A full admin-managed reset flow is future work.
- Authorization policies: `"Owner"` policy (requires `role=owner`) on stats endpoints;
  existing endpoints keep their sala requirement. Register both in `Program.cs`.

### Stats (`StatsController` + `StatsService`)
All require the `Owner` policy. Errors use the existing `ErrorResponse` shape.

- `GET /api/stats/entries?from=&to=&sala=&page=&pageSize=`
  - `from`/`to` required (ISO 8601, inclusive); `sala` optional (filters on `evento`).
  - Validate `to >= from`; default `page=1`, `pageSize=50`, cap `pageSize` (e.g. 200).
  - Returns `{ total, page, pageSize, items: [{ id, fecha, code, name, surname, sala, tipoDocumento, tipo }] }`,
    ordered by `fecha` desc. `sala` is sourced from `evento`.
- `GET /api/stats/visitors?from=&to=&sala=`
  - Distinct visitors grouped by `code`:
    `{ items: [{ code, name, surname, entryCount, firstSeen, lastSeen }] }`,
    ordered by `entryCount` desc.
- `GET /api/stats/salas`
  - Returns the configured sala ids (keys under `Salas:*`) for the filter dropdown.

### CORS
- Add a CORS policy allowing the Vite dev origin (`http://localhost:5173`) and the
  eventual prod origin. Apply in `Program.cs`.

## Frontend (`/Identitu.Dashboard`)

- Vue 3 + Vite + TypeScript, Vue Router, Pinia.
- `stores/auth.ts` — holds the owner JWT (persisted to localStorage), login/logout,
  set-password.
- `api/client.ts` — fetch wrapper that attaches `Authorization: Bearer`, parses the
  `ErrorResponse` shape, and redirects to login on 401.
- Views: `LoginView` (with first-login set-password path on `409 PASSWORD_NOT_SET`),
  `DashboardView`.
- Components: `DateRangePicker`, sala filter `<select>`, `EntriesTable` (paginated),
  `VisitorsTable`.
- `vite.config.ts` proxies `/api` → the .NET server in dev.
- Minimal, clean table UI for MVP; a polished visual pass is future work.

## Data flow

1. Owner logs in → owner JWT stored.
2. Owner picks date range (+ optional sala) → SPA calls `/api/stats/entries` and
   `/api/stats/visitors` with the Bearer token.
3. `StatsService` queries `controlstatics` with EF, applies filters/pagination/grouping,
   returns JSON → rendered in tables.

## Documentation to update (no Swagger; these are hand-maintained source of truth)

When the endpoints are added, update **all** of:
- `README.md` — API section (new Auth + Stats endpoints).
- `docs/overview.html` **and** `docs/overview.es.html` (bilingual).
- `docs/api-tests.html` **and** `docs/api-tests.es.html` (bilingual).
- `.postman/Identitu.Central.postman_collection.json` (and the `postman/` workspace
  export) — add requests for the new endpoints.

## Testing

- **Backend** (xUnit + EF InMemory, matching existing test style):
  - `StatsService`: date-range filtering (inclusive bounds), sala filter, pagination
    (total/page/pageSize), visitor grouping (entryCount/firstSeen/lastSeen).
  - Owner auth: bcrypt verify success/failure, `rol` filter, legacy/non-bcrypt
    `password` → bootstrap path, set-password rejected once a bcrypt hash exists.
- **Frontend** (Vitest + Vue Test Utils, light for MVP):
  - auth store (token persistence, 401 handling), table rendering smoke tests.

## Out of scope (YAGNI for now)

- Per-owner sala scoping (all owners see all salas).
- Charts, heatmaps, peak-times, demographics.
- Capturing denied/unknown entries.
- Full admin-managed password reset (only the first-login bootstrap is in scope).
