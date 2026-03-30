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
