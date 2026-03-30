# Identitu Central Server — Design Spec
**Date:** 2026-03-30
**Scope:** Central Server REST API only (Sala API is a future separate project)

---

## Overview

A REST API in C# (ASP.NET Core .NET 8) for the Identitu casino access control system. The Central Server is the single source of truth for persona (visitor) records. Each Sala (casino room) authenticates via API key → JWT, then calls this API to log entry attempts and receive sync updates via the piggyback pattern.

---

## Architecture

**Approach:** Layered single-project with folders. One `Identitu.Central` project organized into `Controllers/`, `Services/`, `Data/`, `Models/`, `DTOs/`. No separate projects.

**Rule:** Controllers are thin — validate input, call a service, return IActionResult. Services hold all business logic and talk to EF Core. Controllers never access DbContext directly.

```
Identitu.Central/
├── Controllers/
│   ├── AuthController.cs
│   ├── PersonasController.cs
│   └── EntradasController.cs
├── Services/
│   ├── AuthService.cs
│   ├── PersonaService.cs
│   └── EntradaService.cs
├── Data/
│   └── AppDbContext.cs
├── Models/
│   ├── Persona.cs
│   ├── Entrada.cs
│   ├── Cambio.cs
│   └── SalaCredential.cs
├── DTOs/
│   ├── EntradaRequest.cs
│   ├── EntradaResponse.cs
│   ├── PersonaDto.cs
│   └── ErrorResponse.cs
├── Migrations/
├── appsettings.json
├── appsettings.Production.json
└── Program.cs
```

---

## Authentication & Security

### API Key → JWT Flow

1. Sala POSTs `{ "apiKey": "...", "salaId": "Sala1" }` to `POST /api/auth/token`.
2. `AuthService` loads `SalaCredential` for that `salaId` and verifies raw key against `ApiKeyHash` with BCrypt (`BCrypt.Net-Next`).
3. On success, issues a JWT (8h expiry) with claims: `sub = salaId`, `sala = salaId`.
4. All other endpoints require `[Authorize]` — ASP.NET Bearer middleware validates the JWT.
5. Controllers extract `salaId` via `User.FindFirst("sala")` and pass it as a parameter to services.

### API Key Provisioning

Keys are pre-seeded via EF migration. One `SalaCredential` row per Sala with a BCrypt-hashed API key. Raw keys are stored in a password manager / ops docs — never in the repo.

### Config & Secrets

```json
// appsettings.json (committed — safe placeholders only)
{
  "Jwt": { "Secret": "", "Issuer": "IdentituServer", "Audience": "IdentituSalas" },
  "ConnectionStrings": { "Default": "" }
}
```

Environment variables `Jwt__Secret` and `ConnectionStrings__Default` override at runtime (ASP.NET Core maps `__` to nested keys).

---

## Data Models

### Persona
| Field | Type | Notes |
|---|---|---|
| Id | int | PK, auto-increment |
| NumeroDocumento | string | Unique index |
| Nombre | string | |
| HuellaHash | string | Indexed — exact match only, no biometric logic in API |
| Activo | bool | Default true — soft delete flag |
| FechaRegistro | DateTime | UTC, set on insert |
| SalaOrigen | string | SalaId from JWT at registration time |
| UltimoAcceso | DateTime? | Updated on successful entry |

### Entrada
| Field | Type | Notes |
|---|---|---|
| Id | int | PK |
| NumeroDocumento | string | |
| SalaId | string | |
| FechaEntrada | DateTime | UTC |
| Acceso | bool | true = allowed, false = denied |

### Cambio
| Field | Type | Notes |
|---|---|---|
| Id | int | PK |
| TipoCambio | string | "INSERTAR", "ACTUALIZAR", "ELIMINAR", "SUSPENDER" |
| NumeroDocumento | string | |
| PersonaId | int? | |
| FechaCambio | DateTime | UTC — indexed |
| CambiadoPor | string | SalaId from JWT |
| Detalle | string | |

### SalaCredential
| Field | Type | Notes |
|---|---|---|
| SalaId | string | PK |
| ApiKeyHash | string | BCrypt hash |
| Activo | bool | Default true |

### DB Indexes
- `Persona.NumeroDocumento` — unique
- `Persona.HuellaHash` — non-unique (frequent lookup)
- `Cambio.FechaCambio` — non-unique (piggyback sync filter)

---

## API Endpoints

### Error Shape (all errors)
```json
{ "error": "ERROR_CODE", "message": "Human-readable description" }
```

### Auth

**POST /api/auth/token** — No auth required
```json
// Request
{ "apiKey": "raw-key-here", "salaId": "Sala1" }

// 200 Response
{ "token": "eyJ..." }

// 401 Response
{ "error": "INVALID_CREDENTIALS", "message": "Invalid API key or sala ID" }
```

### Personas — All require JWT Bearer

**GET /api/personas/{documento}**
- 200: `PersonaDto` (active only)
- 404: `NOT_FOUND`

**GET /api/personas/huella/{huellaHash}**
- 200: `PersonaDto` (active only, exact string match)
- 404: `NOT_FOUND`

**POST /api/personas**
- Sets `SalaOrigen` from JWT `sala` claim
- Writes `INSERTAR` to Cambio
- 201: `PersonaDto`
- 409: `DUPLICATE_DOCUMENTO` or `DUPLICATE_HUELLA`

**PUT /api/personas/{documento}**
- Writes `ACTUALIZAR` to Cambio
- 200: `PersonaDto`
- 404: `NOT_FOUND`

**DELETE /api/personas/{documento}**
- Soft delete: sets `Activo = false`
- Writes `ELIMINAR` to Cambio
- 204: No Content
- 404: `NOT_FOUND`
- 409: `ALREADY_INACTIVE`

**GET /api/personas/sync?desde={datetime}**
- Returns all personas where `FechaRegistro > desde` OR `Activo` changed after `desde` (via Cambio log)
- In practice: returns all Cambios newer than `desde` date for full sync
- 200: `List<PersonaDto>`
- 400: `INVALID_DATE`

> Route note: `[HttpGet("sync")]` is declared before `[HttpGet("{documento}")]` to prevent ASP.NET Core treating "sync" as a documento value.

### Entradas

**POST /api/entradas** — Piggyback sync endpoint

```json
// Request
{
  "numeroDocumento": "12345678",
  "ultimaSincronizacionLocal": "2026-03-29T10:00:00Z"
}

// 200 Response
{
  "acceso": true,
  "persona": { /* PersonaDto or null */ },
  "cambiosPendientes": [ /* Cambio[] */ ],
  "totalCambios": 3
}
```

**Logic (in order):**
1. Look up `Persona` by `NumeroDocumento` (active only).
2. Set `Acceso = persona != null`.
3. If found, update `Persona.UltimoAcceso = UtcNow`.
4. Insert `Entrada` record with `Acceso` result.
5. Query `Cambios WHERE FechaCambio > request.UltimaSincronizacionLocal`.
6. Return `EntradaResponse`.

All steps in a single `SaveChangesAsync()` call.

---

## Business Rules

- **Never hard delete.** Always soft delete (`Activo = false`).
- **HuellaHash is opaque.** The API stores and retrieves exact strings. No biometric logic.
- **Cambio on every mutation.** POST, PUT, DELETE on personas must write a Cambio record atomically.
- **SalaOrigen / CambiadoPor from JWT.** Never trust the request body for these — always extract from `User.FindFirst("sala")`.
- **Master DB authority.** Salas call POST /api/personas; the Central Server saves and returns the result. Salas never insert locally first.
- **All DB calls async.** Every EF Core operation uses `async/await` (analogous to `await db.query()` in Node).

---

## Packages

| Package | Purpose |
|---|---|
| `Pomelo.EntityFrameworkCore.MySql` | EF Core MySQL provider |
| `Microsoft.AspNetCore.Authentication.JwtBearer` | JWT Bearer middleware |
| `System.IdentityModel.Tokens.Jwt` | JWT generation |
| `BCrypt.Net-Next` | API key hashing |
| `Microsoft.EntityFrameworkCore.InMemory` | Unit test in-memory DB |

---

## Testing

**Unit tests:** `Identitu.Central.Tests` (xUnit) — EF in-memory database.

- `AuthService`: valid key → token, wrong key → null, inactive sala → null
- `PersonaService`: duplicate document → 409, duplicate huella → 409, soft delete sets `Activo = false`, cambio written on each mutation
- `EntradaService`: inactive persona → `Acceso = false`, `UltimoAcceso` updated on success, cambios filtered by date

**No controller tests** — controllers are thin pass-throughs.

**Postman:** Each controller action includes a comment with the exact JSON payload for manual testing.

---

## Tech Stack Summary

- **Framework:** ASP.NET Core Web API (.NET 8)
- **ORM:** Entity Framework Core
- **Database:** MySQL via Pomelo
- **Auth:** JWT Bearer + BCrypt API key hashing
- **Target:** Central Server only (public IP, single deployment)
