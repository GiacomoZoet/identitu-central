# Identitu Central Server

REST API for the Identitu casino access control system. The Central Server is the single source of truth for persona (visitor) records. Each Sala (casino room) authenticates via API key → JWT, then calls this API to log entry attempts and receive sync updates via the piggyback pattern.

## Stack

- **ASP.NET Core Web API** (.NET 10)
- **Entity Framework Core 9** + **Pomelo** (MySQL)
- **JWT Bearer** auth + **BCrypt** API key hashing

## Project Structure

```
Identitu.Central/
├── Controllers/     # Thin — validate, call service, return result
├── Services/        # All business logic
├── Data/            # AppDbContext, EF migrations
├── Models/          # Persona, Entrada, Cambio, SalaCredential
├── DTOs/            # Request/response shapes
└── Program.cs

Identitu.Central.Tests/
└── Services/        # xUnit unit tests (EF InMemory)
```

## Running Locally

### Prerequisites

- .NET 10 SDK
- MySQL 8.x instance

### Environment Variables

| Variable | Description |
|---|---|
| `Jwt__Secret` | HMAC-SHA256 signing key — minimum 32 characters |
| `ConnectionStrings__Default` | MySQL connection string |

### Start

```bash
Jwt__Secret="your-secret-key-minimum-32-characters" \
ConnectionStrings__Default="Server=localhost;Database=identitu;User=root;Password=root;" \
dotnet run --project Identitu.Central
```

### Apply Migrations

```bash
ConnectionStrings__Default="..." dotnet ef database update --project Identitu.Central
```

This creates the schema and seeds one `SalaCredential` row for `Sala1`.

## API

All endpoints except `/api/auth/token` require `Authorization: Bearer <token>`.

### Auth

```
POST /api/auth/token
{ "apiKey": "...", "salaId": "Sala1" }
→ { "token": "eyJ..." }
```

### Personas

```
GET    /api/personas/sync?desde=<ISO8601>
GET    /api/personas/{documento}
GET    /api/personas/huella/{huellaHash}
POST   /api/personas
PUT    /api/personas/{documento}
DELETE /api/personas/{documento}   (soft delete)
```

### Entradas (piggyback sync)

```
POST /api/entradas
{ "numeroDocumento": "12345678", "ultimaSincronizacionLocal": "2026-01-01T00:00:00Z" }
→ { "acceso": true, "persona": {...}, "cambiosPendientes": [...], "totalCambios": 1 }
```

Logs the entry attempt and returns all `Cambio` records newer than `ultimaSincronizacionLocal` in a single transaction.

### Owner Auth (dashboard)

```
POST /api/auth/owner/login
{ "login": "admin", "password": "..." }
→ 200 { "token": "eyJ..." }
→ 401 { "error": "INVALID_CREDENTIALS", ... }
→ 409 { "error": "PASSWORD_NOT_SET", ... }   # first login: call set-password

POST /api/auth/owner/set-password           # bootstrap only (when no hash set)
{ "login": "admin", "newPassword": "..." }
→ 204
→ 409 { "error": "PASSWORD_ALREADY_SET", ... }
```

Owner tokens carry `role=owner` and authorize the Stats endpoints. Owner = a
`users` row with `rol = 1` (configurable via `Owner:Rol`).

### Stats (owner token required)

```
GET /api/stats/entries?from=<ISO>&to=<ISO>&sala=<id>&page=1&pageSize=50
→ { "total": N, "page": 1, "pageSize": 50, "items": [ { "id","fecha","code","name","surname","sala","tipoDocumento","tipo" } ] }

GET /api/stats/visitors?from=<ISO>&to=<ISO>&sala=<id>
→ [ { "code","name","surname","entryCount","firstSeen","lastSeen" } ]

GET /api/stats/salas
→ [ "Sala1", "Sala2" ]

GET /api/stats/visitors/<code>
→ { "code","name","surname","documentType","dateOfBirth","email","phone","totalEntries","firstSeen","lastSeen","bySala": [ { "sala","count" } ] }
→ 404 { "error": "NOT_FOUND", ... }   # no entries at all for this code

GET /api/stats/visitors/<code>/entries?page=1&pageSize=50
→ { "total": N, "page": 1, "pageSize": 50, "items": [ ... ] }   # same item shape as /api/stats/entries, all-time, newest first
```

Requires an owner JWT (`role=owner`) obtained from `POST /api/auth/owner/login`.
`/api/stats/entries`: 400 `MISSING_RANGE` if `from`/`to` absent; 400 `INVALID_RANGE` if `to` < `from`; `pageSize` capped at 200.

### Error Shape

All errors return:
```json
{ "error": "ERROR_CODE", "message": "Human-readable description" }
```

## Tests

```bash
dotnet test
```

25 unit tests across `AuthService`, `PersonaService`, and `EntradaService` using EF Core InMemory.

## Migrations (design-time)

The `AppDbContextFactory` reads the connection string from `IDENTITU_DESIGN_CS`:

```bash
IDENTITU_DESIGN_CS="Server=localhost;Database=identitu_design;User=root;Password=root;" \
dotnet ef migrations add <MigrationName> --project Identitu.Central
```
