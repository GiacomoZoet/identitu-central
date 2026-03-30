# Identitu Central Server — Implementation Plan


**Goal:** Build the Identitu Central Server REST API — a JWT-secured ASP.NET Core Web API backed by MySQL that manages casino visitor (Persona) records, logs entry attempts, and returns pending sync changes via the piggyback pattern.

**Architecture:** Single layered project (`Identitu.Central`) with `Controllers/`, `Services/`, `Data/`, `Models/`, `DTOs/` folders. Controllers are thin pass-throughs; all business logic lives in services. A companion `Identitu.Central.Tests` xUnit project uses EF in-memory databases for service-level tests.

**Tech Stack:** .NET 8, ASP.NET Core Web API, Entity Framework Core, Pomelo MySQL provider, JWT Bearer auth, BCrypt.Net-Next, xUnit.

---

## File Map

| File | Responsibility |
|---|---|
| `Identitu.Central/Models/Persona.cs` | EF model — visitor record |
| `Identitu.Central/Models/Entrada.cs` | EF model — entry attempt log |
| `Identitu.Central/Models/Cambio.cs` | EF model — change log for sync |
| `Identitu.Central/Models/SalaCredential.cs` | EF model — API key per Sala |
| `Identitu.Central/DTOs/PersonaDto.cs` | Response DTO + `From(Persona)` factory |
| `Identitu.Central/DTOs/EntradaRequest.cs` | Request body for POST /api/entradas |
| `Identitu.Central/DTOs/EntradaResponse.cs` | Response for POST /api/entradas |
| `Identitu.Central/DTOs/ErrorResponse.cs` | Shared error shape `{ error, message }` |
| `Identitu.Central/DTOs/TokenRequest.cs` | Request body for POST /api/auth/token |
| `Identitu.Central/DTOs/TokenResponse.cs` | Response for POST /api/auth/token |
| `Identitu.Central/DTOs/CreatePersonaRequest.cs` | Request body for POST /api/personas |
| `Identitu.Central/DTOs/UpdatePersonaRequest.cs` | Request body for PUT /api/personas/{doc} |
| `Identitu.Central/Services/ServiceException.cs` | Domain exception with `ErrorCode` |
| `Identitu.Central/Services/JwtConfig.cs` | Typed config POCO for `appsettings.json` Jwt section |
| `Identitu.Central/Services/AuthService.cs` | API key validation + JWT generation |
| `Identitu.Central/Services/PersonaService.cs` | Persona CRUD + cambio writes |
| `Identitu.Central/Services/EntradaService.cs` | Entry log + piggyback sync |
| `Identitu.Central/Data/AppDbContext.cs` | EF DbContext with indexes |
| `Identitu.Central/Controllers/AuthController.cs` | POST /api/auth/token |
| `Identitu.Central/Controllers/PersonasController.cs` | All /api/personas endpoints |
| `Identitu.Central/Controllers/EntradasController.cs` | POST /api/entradas |
| `Identitu.Central/Program.cs` | App bootstrap, DI, middleware |
| `Identitu.Central/appsettings.json` | Safe config defaults (committed) |
| `Identitu.Central/appsettings.Production.json` | Empty override (env vars supply secrets) |
| `Identitu.Central.Tests/Services/AuthServiceTests.cs` | Unit tests for AuthService |
| `Identitu.Central.Tests/Services/PersonaServiceTests.cs` | Unit tests for PersonaService |
| `Identitu.Central.Tests/Services/EntradaServiceTests.cs` | Unit tests for EntradaService |

---

## Task 1: Scaffold Solution

**Files:**
- Create: `Identitu.sln`
- Create: `Identitu.Central/` (webapi project)
- Create: `Identitu.Central.Tests/` (xunit project)

- [ ] **Step 1: Create solution and projects**

```bash
cd /Users/giacomozoet/Documents/gistra
dotnet new sln -n Identitu
dotnet new webapi -n Identitu.Central --use-controllers --no-openapi
dotnet new xunit -n Identitu.Central.Tests
dotnet sln add Identitu.Central/Identitu.Central.csproj
dotnet sln add Identitu.Central.Tests/Identitu.Central.Tests.csproj
dotnet add Identitu.Central.Tests/Identitu.Central.Tests.csproj reference Identitu.Central/Identitu.Central.csproj
```

Expected: no errors, solution file created.

- [ ] **Step 2: Delete the generated boilerplate**

```bash
rm Identitu.Central/Controllers/WeatherForecastController.cs
rm Identitu.Central/WeatherForecast.cs
```

- [ ] **Step 3: Install packages in main project**

```bash
dotnet add Identitu.Central package Pomelo.EntityFrameworkCore.MySql
dotnet add Identitu.Central package Microsoft.AspNetCore.Authentication.JwtBearer
dotnet add Identitu.Central package System.IdentityModel.Tokens.Jwt
dotnet add Identitu.Central package BCrypt.Net-Next
dotnet add Identitu.Central package Microsoft.EntityFrameworkCore.Design
```

Expected: all packages resolve without conflict.

- [ ] **Step 4: Install packages in test project**

```bash
dotnet add Identitu.Central.Tests package Microsoft.EntityFrameworkCore.InMemory
dotnet add Identitu.Central.Tests package BCrypt.Net-Next
```

- [ ] **Step 5: Create folder structure in main project**

```bash
mkdir -p Identitu.Central/Models
mkdir -p Identitu.Central/DTOs
mkdir -p Identitu.Central/Services
mkdir -p Identitu.Central/Data
mkdir -p Identitu.Central.Tests/Services
```

- [ ] **Step 6: Commit**

```bash
git init
git add .
git commit -m "chore: scaffold Identitu.Central solution with xUnit test project"
```

---

## Task 2: Models, DTOs, and ServiceException

**Files:**
- Create: `Identitu.Central/Models/Persona.cs`
- Create: `Identitu.Central/Models/Entrada.cs`
- Create: `Identitu.Central/Models/Cambio.cs`
- Create: `Identitu.Central/Models/SalaCredential.cs`
- Create: `Identitu.Central/DTOs/PersonaDto.cs`
- Create: `Identitu.Central/DTOs/EntradaRequest.cs`
- Create: `Identitu.Central/DTOs/EntradaResponse.cs`
- Create: `Identitu.Central/DTOs/ErrorResponse.cs`
- Create: `Identitu.Central/DTOs/TokenRequest.cs`
- Create: `Identitu.Central/DTOs/TokenResponse.cs`
- Create: `Identitu.Central/DTOs/CreatePersonaRequest.cs`
- Create: `Identitu.Central/DTOs/UpdatePersonaRequest.cs`
- Create: `Identitu.Central/Services/ServiceException.cs`

- [ ] **Step 1: Create `Persona.cs`**

```csharp
// Identitu.Central/Models/Persona.cs
namespace Identitu.Central.Models;

public class Persona
{
    public int Id { get; set; }
    public string NumeroDocumento { get; set; } = "";
    public string Nombre { get; set; } = "";
    public string HuellaHash { get; set; } = "";
    public bool Activo { get; set; } = true;
    public DateTime FechaRegistro { get; set; } = DateTime.UtcNow;
    public string SalaOrigen { get; set; } = "";
    public DateTime? UltimoAcceso { get; set; }
}
```

- [ ] **Step 2: Create `Entrada.cs`**

```csharp
// Identitu.Central/Models/Entrada.cs
namespace Identitu.Central.Models;

public class Entrada
{
    public int Id { get; set; }
    public string NumeroDocumento { get; set; } = "";
    public string SalaId { get; set; } = "";
    public DateTime FechaEntrada { get; set; } = DateTime.UtcNow;
    public bool Acceso { get; set; }
}
```

- [ ] **Step 3: Create `Cambio.cs`**

```csharp
// Identitu.Central/Models/Cambio.cs
namespace Identitu.Central.Models;

public class Cambio
{
    public int Id { get; set; }
    public string TipoCambio { get; set; } = "";   // INSERTAR | ACTUALIZAR | ELIMINAR | SUSPENDER
    public string NumeroDocumento { get; set; } = "";
    public int? PersonaId { get; set; }
    public DateTime FechaCambio { get; set; } = DateTime.UtcNow;
    public string CambiadoPor { get; set; } = "";  // SalaId from JWT
    public string? Detalle { get; set; }
}
```

- [ ] **Step 4: Create `SalaCredential.cs`**

```csharp
// Identitu.Central/Models/SalaCredential.cs
namespace Identitu.Central.Models;

public class SalaCredential
{
    public string SalaId { get; set; } = "";   // PK
    public string ApiKeyHash { get; set; } = ""; // BCrypt hash
    public bool Activo { get; set; } = true;
}
```

- [ ] **Step 5: Create `PersonaDto.cs`**

`PersonaDto.From()` is the single place that maps a `Persona` model to its response shape. Both `PersonaService` and `EntradaService` use this factory method.

```csharp
// Identitu.Central/DTOs/PersonaDto.cs
using Identitu.Central.Models;

namespace Identitu.Central.DTOs;

public class PersonaDto
{
    public int Id { get; set; }
    public string NumeroDocumento { get; set; } = "";
    public string Nombre { get; set; } = "";
    public string HuellaHash { get; set; } = "";
    public bool Activo { get; set; }
    public DateTime FechaRegistro { get; set; }
    public string SalaOrigen { get; set; } = "";
    public DateTime? UltimoAcceso { get; set; }

    public static PersonaDto From(Persona p) => new()
    {
        Id = p.Id,
        NumeroDocumento = p.NumeroDocumento,
        Nombre = p.Nombre,
        HuellaHash = p.HuellaHash,
        Activo = p.Activo,
        FechaRegistro = p.FechaRegistro,
        SalaOrigen = p.SalaOrigen,
        UltimoAcceso = p.UltimoAcceso
    };
}
```

- [ ] **Step 6: Create `EntradaRequest.cs`**

```csharp
// Identitu.Central/DTOs/EntradaRequest.cs
namespace Identitu.Central.DTOs;

public class EntradaRequest
{
    public string NumeroDocumento { get; set; } = "";
    public DateTime UltimaSincronizacionLocal { get; set; }
}
```

- [ ] **Step 7: Create `EntradaResponse.cs`**

```csharp
// Identitu.Central/DTOs/EntradaResponse.cs
using Identitu.Central.Models;

namespace Identitu.Central.DTOs;

public class EntradaResponse
{
    public bool Acceso { get; set; }
    public PersonaDto? Persona { get; set; }
    public List<Cambio> CambiosPendientes { get; set; } = new();
    public int TotalCambios { get; set; }
}
```

- [ ] **Step 8: Create `ErrorResponse.cs`**

```csharp
// Identitu.Central/DTOs/ErrorResponse.cs
namespace Identitu.Central.DTOs;

public class ErrorResponse
{
    public string Error { get; set; } = "";
    public string Message { get; set; } = "";
}
```

- [ ] **Step 9: Create `TokenRequest.cs` and `TokenResponse.cs`**

```csharp
// Identitu.Central/DTOs/TokenRequest.cs
namespace Identitu.Central.DTOs;

public class TokenRequest
{
    public string ApiKey { get; set; } = "";
    public string SalaId { get; set; } = "";
}
```

```csharp
// Identitu.Central/DTOs/TokenResponse.cs
namespace Identitu.Central.DTOs;

public class TokenResponse
{
    public string Token { get; set; } = "";
}
```

- [ ] **Step 10: Create `CreatePersonaRequest.cs` and `UpdatePersonaRequest.cs`**

```csharp
// Identitu.Central/DTOs/CreatePersonaRequest.cs
namespace Identitu.Central.DTOs;

public class CreatePersonaRequest
{
    public string NumeroDocumento { get; set; } = "";
    public string Nombre { get; set; } = "";
    public string HuellaHash { get; set; } = "";
}
```

```csharp
// Identitu.Central/DTOs/UpdatePersonaRequest.cs
namespace Identitu.Central.DTOs;

public class UpdatePersonaRequest
{
    public string? Nombre { get; set; }
    public string? HuellaHash { get; set; }
}
```

- [ ] **Step 11: Create `ServiceException.cs`**

Controllers catch this exception and map `ErrorCode` to the correct HTTP status. Think of it like raising a custom exception in Flask that a middleware turns into a JSON response.

```csharp
// Identitu.Central/Services/ServiceException.cs
namespace Identitu.Central.Services;

public class ServiceException : Exception
{
    public string ErrorCode { get; }

    public ServiceException(string errorCode, string message) : base(message)
    {
        ErrorCode = errorCode;
    }
}
```

- [ ] **Step 12: Build to verify no compile errors**

```bash
dotnet build Identitu.Central
```

Expected: `Build succeeded. 0 Error(s)`

- [ ] **Step 13: Commit**

```bash
git add Identitu.Central/Models/ Identitu.Central/DTOs/ Identitu.Central/Services/ServiceException.cs
git commit -m "feat: add models, DTOs, and ServiceException"
```

---

## Task 3: AppDbContext

**Files:**
- Create: `Identitu.Central/Data/AppDbContext.cs`

- [ ] **Step 1: Create `AppDbContext.cs`**

```csharp
// Identitu.Central/Data/AppDbContext.cs
using Identitu.Central.Models;
using Microsoft.EntityFrameworkCore;

namespace Identitu.Central.Data;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    public DbSet<Persona> Personas => Set<Persona>();
    public DbSet<Entrada> Entradas => Set<Entrada>();
    public DbSet<Cambio> Cambios => Set<Cambio>();
    public DbSet<SalaCredential> SalaCredentials => Set<SalaCredential>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        // Persona: unique index on NumeroDocumento, regular index on HuellaHash
        modelBuilder.Entity<Persona>(e =>
        {
            e.HasIndex(p => p.NumeroDocumento).IsUnique();
            e.HasIndex(p => p.HuellaHash);
        });

        // Cambio: index on FechaCambio — piggyback sync queries filter heavily on this
        modelBuilder.Entity<Cambio>(e =>
        {
            e.HasIndex(c => c.FechaCambio);
        });

        // SalaCredential: string PK (no auto-increment)
        modelBuilder.Entity<SalaCredential>(e =>
        {
            e.HasKey(s => s.SalaId);
        });
    }
}
```

- [ ] **Step 2: Build to verify**

```bash
dotnet build Identitu.Central
```

Expected: `Build succeeded. 0 Error(s)`

- [ ] **Step 3: Commit**

```bash
git add Identitu.Central/Data/AppDbContext.cs
git commit -m "feat: add AppDbContext with EF indexes"
```

---

## Task 4: Program.cs and Configuration

**Files:**
- Create: `Identitu.Central/Services/JwtConfig.cs`
- Modify: `Identitu.Central/Program.cs`
- Modify: `Identitu.Central/appsettings.json`
- Create: `Identitu.Central/appsettings.Production.json`

- [ ] **Step 1: Create `JwtConfig.cs`**

```csharp
// Identitu.Central/Services/JwtConfig.cs
namespace Identitu.Central.Services;

public class JwtConfig
{
    public string Secret { get; set; } = "";
    public string Issuer { get; set; } = "";
    public string Audience { get; set; } = "";
}
```

- [ ] **Step 2: Write `Program.cs`**

Replace the entire generated `Program.cs` with:

```csharp
// Identitu.Central/Program.cs
using System.Text;
using Identitu.Central.Data;
using Identitu.Central.Services;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();

// MySQL via Pomelo EF Core
var connectionString = builder.Configuration.GetConnectionString("Default")!;
builder.Services.AddDbContext<AppDbContext>(opt =>
    opt.UseMySql(connectionString, ServerVersion.AutoDetect(connectionString)));

// Bind Jwt section to JwtConfig POCO
builder.Services.Configure<JwtConfig>(builder.Configuration.GetSection("Jwt"));

// JWT Bearer authentication
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        var jwtSection = builder.Configuration.GetSection("Jwt");
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = jwtSection["Issuer"],
            ValidAudience = jwtSection["Audience"],
            IssuerSigningKey = new SymmetricSecurityKey(
                Encoding.UTF8.GetBytes(jwtSection["Secret"]!))
        };
    });

builder.Services.AddAuthorization();

// Register services (scoped = one instance per HTTP request, like Flask's g)
builder.Services.AddScoped<AuthService>();
builder.Services.AddScoped<PersonaService>();
builder.Services.AddScoped<EntradaService>();

var app = builder.Build();

app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();

app.Run();
```

- [ ] **Step 3: Write `appsettings.json`**

Replace the generated file:

```json
{
  "Jwt": {
    "Secret": "",
    "Issuer": "IdentituServer",
    "Audience": "IdentituSalas"
  },
  "ConnectionStrings": {
    "Default": ""
  },
  "Logging": {
    "LogLevel": {
      "Default": "Information",
      "Microsoft.AspNetCore": "Warning"
    }
  },
  "AllowedHosts": "*"
}
```

> **Secrets at runtime:** Set env vars `Jwt__Secret` and `ConnectionStrings__Default` (ASP.NET Core maps `__` to nested keys — same as `os.environ` in Python). Never commit real values.

- [ ] **Step 4: Create `appsettings.Production.json`**

```json
{}
```

- [ ] **Step 5: Build to verify**

```bash
dotnet build Identitu.Central
```

Expected: `Build succeeded. 0 Error(s)`

Note: The build will warn about `AuthService`, `PersonaService`, `EntradaService` not existing yet — that's fine, we'll add them next.

Actually — add stub service files so Program.cs compiles:

```csharp
// Identitu.Central/Services/AuthService.cs  (temporary stub — will be replaced in Task 5)
using Identitu.Central.Data;
using Microsoft.Extensions.Options;
namespace Identitu.Central.Services;
public class AuthService(AppDbContext db, IOptions<JwtConfig> jwt) { }
```

```csharp
// Identitu.Central/Services/PersonaService.cs  (temporary stub — will be replaced in Task 7)
using Identitu.Central.Data;
namespace Identitu.Central.Services;
public class PersonaService(AppDbContext db) { }
```

```csharp
// Identitu.Central/Services/EntradaService.cs  (temporary stub — will be replaced in Task 9)
using Identitu.Central.Data;
namespace Identitu.Central.Services;
public class EntradaService(AppDbContext db) { }
```

```bash
dotnet build Identitu.Central
```

Expected: `Build succeeded. 0 Error(s)`

- [ ] **Step 6: Commit**

```bash
git add Identitu.Central/Services/JwtConfig.cs Identitu.Central/Program.cs \
        Identitu.Central/appsettings.json Identitu.Central/appsettings.Production.json \
        Identitu.Central/Services/AuthService.cs Identitu.Central/Services/PersonaService.cs \
        Identitu.Central/Services/EntradaService.cs
git commit -m "feat: configure Program.cs with JWT auth, MySQL, and service DI"
```

---

## Task 5: AuthService (TDD)

**Files:**
- Create: `Identitu.Central.Tests/Services/AuthServiceTests.cs`
- Modify: `Identitu.Central/Services/AuthService.cs` (replace stub)

- [ ] **Step 1: Write the failing tests**

```csharp
// Identitu.Central.Tests/Services/AuthServiceTests.cs
using Identitu.Central.Data;
using Identitu.Central.Models;
using Identitu.Central.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Identitu.Central.Tests.Services;

public class AuthServiceTests
{
    private static AppDbContext CreateContext() =>
        new(new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options);

    private static IOptions<JwtConfig> JwtOptions() =>
        Options.Create(new JwtConfig
        {
            Secret = "test-secret-key-must-be-at-least-32-characters!",
            Issuer = "IdentituServer",
            Audience = "IdentituSalas"
        });

    [Fact]
    public async Task ValidKey_ReturnsNonNullToken()
    {
        using var ctx = CreateContext();
        ctx.SalaCredentials.Add(new SalaCredential
        {
            SalaId = "Sala1",
            ApiKeyHash = BCrypt.Net.BCrypt.HashPassword("secret"),
            Activo = true
        });
        await ctx.SaveChangesAsync();

        var service = new AuthService(ctx, JwtOptions());
        var token = await service.ValidateAndGenerateTokenAsync("secret", "Sala1");

        Assert.NotNull(token);
    }

    [Fact]
    public async Task WrongKey_ReturnsNull()
    {
        using var ctx = CreateContext();
        ctx.SalaCredentials.Add(new SalaCredential
        {
            SalaId = "Sala1",
            ApiKeyHash = BCrypt.Net.BCrypt.HashPassword("secret"),
            Activo = true
        });
        await ctx.SaveChangesAsync();

        var service = new AuthService(ctx, JwtOptions());
        var token = await service.ValidateAndGenerateTokenAsync("wrong-key", "Sala1");

        Assert.Null(token);
    }

    [Fact]
    public async Task InactiveSala_ReturnsNull()
    {
        using var ctx = CreateContext();
        ctx.SalaCredentials.Add(new SalaCredential
        {
            SalaId = "Sala2",
            ApiKeyHash = BCrypt.Net.BCrypt.HashPassword("key2"),
            Activo = false
        });
        await ctx.SaveChangesAsync();

        var service = new AuthService(ctx, JwtOptions());
        var token = await service.ValidateAndGenerateTokenAsync("key2", "Sala2");

        Assert.Null(token);
    }

    [Fact]
    public async Task UnknownSalaId_ReturnsNull()
    {
        using var ctx = CreateContext();

        var service = new AuthService(ctx, JwtOptions());
        var token = await service.ValidateAndGenerateTokenAsync("anykey", "NonExistent");

        Assert.Null(token);
    }
}
```

- [ ] **Step 2: Run tests — verify they fail**

```bash
dotnet test Identitu.Central.Tests --filter "FullyQualifiedName~AuthServiceTests"
```

Expected: 4 tests fail with `NullReferenceException` or method-not-found — the stub `AuthService` has no implementation.

- [ ] **Step 3: Implement `AuthService.cs`** (replace the stub entirely)

```csharp
// Identitu.Central/Services/AuthService.cs
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Identitu.Central.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace Identitu.Central.Services;

public class AuthService
{
    private readonly AppDbContext _db;
    private readonly JwtConfig _jwt;

    public AuthService(AppDbContext db, IOptions<JwtConfig> jwtOptions)
    {
        _db = db;
        _jwt = jwtOptions.Value;
    }

    /// <summary>
    /// Validates a raw API key against the stored BCrypt hash for the given salaId.
    /// Returns a signed JWT on success, null on failure.
    /// </summary>
    public async Task<string?> ValidateAndGenerateTokenAsync(string apiKey, string salaId)
    {
        var credential = await _db.SalaCredentials
            .FirstOrDefaultAsync(s => s.SalaId == salaId && s.Activo);

        if (credential == null || !BCrypt.Net.BCrypt.Verify(apiKey, credential.ApiKeyHash))
            return null;

        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_jwt.Secret));
        var signingCredentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

        var claims = new[]
        {
            new Claim(JwtRegisteredClaimNames.Sub, salaId),
            new Claim("sala", salaId)  // extracted by controllers: User.FindFirst("sala")
        };

        var token = new JwtSecurityToken(
            issuer: _jwt.Issuer,
            audience: _jwt.Audience,
            claims: claims,
            expires: DateTime.UtcNow.AddHours(8),
            signingCredentials: signingCredentials
        );

        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}
```

- [ ] **Step 4: Run tests — verify they pass**

```bash
dotnet test Identitu.Central.Tests --filter "FullyQualifiedName~AuthServiceTests"
```

Expected:
```
Passed! - Failed: 0, Passed: 4, Skipped: 0
```

- [ ] **Step 5: Commit**

```bash
git add Identitu.Central/Services/AuthService.cs Identitu.Central.Tests/Services/AuthServiceTests.cs
git commit -m "feat: implement AuthService with BCrypt API key validation and JWT generation"
```

---

## Task 6: AuthController

**Files:**
- Create: `Identitu.Central/Controllers/AuthController.cs`

- [ ] **Step 1: Create `AuthController.cs`**

```csharp
// Identitu.Central/Controllers/AuthController.cs
using Identitu.Central.DTOs;
using Identitu.Central.Services;
using Microsoft.AspNetCore.Mvc;

namespace Identitu.Central.Controllers;

[ApiController]
[Route("api/[controller]")]
public class AuthController : ControllerBase
{
    private readonly AuthService _auth;

    public AuthController(AuthService auth)
    {
        _auth = auth;
    }

    // POST /api/auth/token
    // Postman body: { "apiKey": "your-raw-key", "salaId": "Sala1" }
    [HttpPost("token")]
    public async Task<IActionResult> Token([FromBody] TokenRequest req)
    {
        var token = await _auth.ValidateAndGenerateTokenAsync(req.ApiKey, req.SalaId);

        if (token == null)
            return Unauthorized(new ErrorResponse
            {
                Error = "INVALID_CREDENTIALS",
                Message = "Invalid API key or sala ID."
            });

        return Ok(new TokenResponse { Token = token });
    }
}
```

- [ ] **Step 2: Build**

```bash
dotnet build Identitu.Central
```

Expected: `Build succeeded. 0 Error(s)`

- [ ] **Step 3: Commit**

```bash
git add Identitu.Central/Controllers/AuthController.cs
git commit -m "feat: add AuthController POST /api/auth/token"
```

---

## Task 7: PersonaService (TDD)

**Files:**
- Create: `Identitu.Central.Tests/Services/PersonaServiceTests.cs`
- Modify: `Identitu.Central/Services/PersonaService.cs` (replace stub)

- [ ] **Step 1: Write the failing tests**

```csharp
// Identitu.Central.Tests/Services/PersonaServiceTests.cs
using Identitu.Central.Data;
using Identitu.Central.DTOs;
using Identitu.Central.Models;
using Identitu.Central.Services;
using Microsoft.EntityFrameworkCore;

namespace Identitu.Central.Tests.Services;

public class PersonaServiceTests
{
    private static AppDbContext CreateContext() =>
        new(new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options);

    // ── GetByDocumento ──────────────────────────────────────────────────────

    [Fact]
    public async Task GetByDocumento_ActivePersona_ReturnsDto()
    {
        using var ctx = CreateContext();
        ctx.Personas.Add(new Persona
        {
            NumeroDocumento = "12345678",
            Nombre = "Ana Torres",
            HuellaHash = "hashA",
            Activo = true,
            FechaRegistro = DateTime.UtcNow,
            SalaOrigen = "Sala1"
        });
        await ctx.SaveChangesAsync();

        var service = new PersonaService(ctx);
        var dto = await service.GetByDocumentoAsync("12345678");

        Assert.NotNull(dto);
        Assert.Equal("Ana Torres", dto!.Nombre);
    }

    [Fact]
    public async Task GetByDocumento_InactivePersona_ReturnsNull()
    {
        using var ctx = CreateContext();
        ctx.Personas.Add(new Persona
        {
            NumeroDocumento = "99999999",
            Nombre = "Bob",
            HuellaHash = "hashB",
            Activo = false,
            FechaRegistro = DateTime.UtcNow,
            SalaOrigen = "Sala1"
        });
        await ctx.SaveChangesAsync();

        var service = new PersonaService(ctx);
        var dto = await service.GetByDocumentoAsync("99999999");

        Assert.Null(dto);
    }

    // ── CreateAsync ─────────────────────────────────────────────────────────

    [Fact]
    public async Task CreateAsync_DuplicateDocumento_ThrowsServiceException()
    {
        using var ctx = CreateContext();
        ctx.Personas.Add(new Persona
        {
            NumeroDocumento = "11111111",
            Nombre = "Ana",
            HuellaHash = "hashX",
            Activo = true,
            FechaRegistro = DateTime.UtcNow,
            SalaOrigen = "Sala1"
        });
        await ctx.SaveChangesAsync();

        var service = new PersonaService(ctx);
        var req = new CreatePersonaRequest
        {
            NumeroDocumento = "11111111",
            Nombre = "Other",
            HuellaHash = "hashY"
        };

        var ex = await Assert.ThrowsAsync<ServiceException>(() => service.CreateAsync(req, "Sala1"));
        Assert.Equal("DUPLICATE_DOCUMENTO", ex.ErrorCode);
    }

    [Fact]
    public async Task CreateAsync_DuplicateHuella_ThrowsServiceException()
    {
        using var ctx = CreateContext();
        ctx.Personas.Add(new Persona
        {
            NumeroDocumento = "22222222",
            Nombre = "Ana",
            HuellaHash = "sameHash",
            Activo = true,
            FechaRegistro = DateTime.UtcNow,
            SalaOrigen = "Sala1"
        });
        await ctx.SaveChangesAsync();

        var service = new PersonaService(ctx);
        var req = new CreatePersonaRequest
        {
            NumeroDocumento = "33333333",
            Nombre = "Other",
            HuellaHash = "sameHash"
        };

        var ex = await Assert.ThrowsAsync<ServiceException>(() => service.CreateAsync(req, "Sala1"));
        Assert.Equal("DUPLICATE_HUELLA", ex.ErrorCode);
    }

    [Fact]
    public async Task CreateAsync_WritesInsertarCambio_WithSalaId()
    {
        using var ctx = CreateContext();
        var service = new PersonaService(ctx);
        var req = new CreatePersonaRequest
        {
            NumeroDocumento = "44444444",
            Nombre = "Carlos",
            HuellaHash = "hashC"
        };

        await service.CreateAsync(req, "Sala2");

        var cambio = await ctx.Cambios.FirstOrDefaultAsync(c => c.NumeroDocumento == "44444444");
        Assert.NotNull(cambio);
        Assert.Equal("INSERTAR", cambio!.TipoCambio);
        Assert.Equal("Sala2", cambio.CambiadoPor);
    }

    [Fact]
    public async Task CreateAsync_SetsSalaOrigenFromJwt()
    {
        using var ctx = CreateContext();
        var service = new PersonaService(ctx);
        var req = new CreatePersonaRequest
        {
            NumeroDocumento = "55555555",
            Nombre = "Diana",
            HuellaHash = "hashD"
        };

        var dto = await service.CreateAsync(req, "Sala3");

        Assert.Equal("Sala3", dto.SalaOrigen);
    }

    // ── SoftDeleteAsync ─────────────────────────────────────────────────────

    [Fact]
    public async Task SoftDeleteAsync_SetsActivoFalse_AndWritesEliminarCambio()
    {
        using var ctx = CreateContext();
        ctx.Personas.Add(new Persona
        {
            NumeroDocumento = "66666666",
            Nombre = "Eva",
            HuellaHash = "hashE",
            Activo = true,
            FechaRegistro = DateTime.UtcNow,
            SalaOrigen = "Sala1"
        });
        await ctx.SaveChangesAsync();

        var service = new PersonaService(ctx);
        await service.SoftDeleteAsync("66666666", "Sala1");

        var persona = await ctx.Personas.FirstAsync(p => p.NumeroDocumento == "66666666");
        Assert.False(persona.Activo);

        var cambio = await ctx.Cambios.FirstOrDefaultAsync(c => c.NumeroDocumento == "66666666");
        Assert.NotNull(cambio);
        Assert.Equal("ELIMINAR", cambio!.TipoCambio);
    }

    [Fact]
    public async Task SoftDeleteAsync_AlreadyInactive_ThrowsServiceException()
    {
        using var ctx = CreateContext();
        ctx.Personas.Add(new Persona
        {
            NumeroDocumento = "77777777",
            Nombre = "Fran",
            HuellaHash = "hashF",
            Activo = false,
            FechaRegistro = DateTime.UtcNow,
            SalaOrigen = "Sala1"
        });
        await ctx.SaveChangesAsync();

        var service = new PersonaService(ctx);
        var ex = await Assert.ThrowsAsync<ServiceException>(
            () => service.SoftDeleteAsync("77777777", "Sala1"));

        Assert.Equal("ALREADY_INACTIVE", ex.ErrorCode);
    }

    [Fact]
    public async Task SoftDeleteAsync_NotFound_ThrowsServiceException()
    {
        using var ctx = CreateContext();
        var service = new PersonaService(ctx);

        var ex = await Assert.ThrowsAsync<ServiceException>(
            () => service.SoftDeleteAsync("00000000", "Sala1"));

        Assert.Equal("NOT_FOUND", ex.ErrorCode);
    }

    // ── UpdateAsync ─────────────────────────────────────────────────────────

    [Fact]
    public async Task UpdateAsync_WritesActualizarCambio()
    {
        using var ctx = CreateContext();
        ctx.Personas.Add(new Persona
        {
            NumeroDocumento = "88888888",
            Nombre = "Gus",
            HuellaHash = "hashG",
            Activo = true,
            FechaRegistro = DateTime.UtcNow,
            SalaOrigen = "Sala1"
        });
        await ctx.SaveChangesAsync();

        var service = new PersonaService(ctx);
        await service.UpdateAsync("88888888", new UpdatePersonaRequest { Nombre = "Gustavo" }, "Sala1");

        var cambio = await ctx.Cambios.FirstOrDefaultAsync(c => c.NumeroDocumento == "88888888");
        Assert.NotNull(cambio);
        Assert.Equal("ACTUALIZAR", cambio!.TipoCambio);
    }

    [Fact]
    public async Task UpdateAsync_NotFound_ThrowsServiceException()
    {
        using var ctx = CreateContext();
        var service = new PersonaService(ctx);

        var ex = await Assert.ThrowsAsync<ServiceException>(
            () => service.UpdateAsync("00000001", new UpdatePersonaRequest { Nombre = "X" }, "Sala1"));

        Assert.Equal("NOT_FOUND", ex.ErrorCode);
    }
}
```

- [ ] **Step 2: Run tests — verify they fail**

```bash
dotnet test Identitu.Central.Tests --filter "FullyQualifiedName~PersonaServiceTests"
```

Expected: all tests fail — stub `PersonaService` has no methods.

- [ ] **Step 3: Implement `PersonaService.cs`** (replace the stub entirely)

```csharp
// Identitu.Central/Services/PersonaService.cs
using Identitu.Central.Data;
using Identitu.Central.DTOs;
using Identitu.Central.Models;
using Microsoft.EntityFrameworkCore;

namespace Identitu.Central.Services;

public class PersonaService
{
    private readonly AppDbContext _db;

    public PersonaService(AppDbContext db)
    {
        _db = db;
    }

    public async Task<PersonaDto?> GetByDocumentoAsync(string documento)
    {
        var persona = await _db.Personas
            .FirstOrDefaultAsync(p => p.NumeroDocumento == documento && p.Activo);

        return persona == null ? null : PersonaDto.From(persona);
    }

    public async Task<PersonaDto?> GetByHuellaAsync(string huellaHash)
    {
        var persona = await _db.Personas
            .FirstOrDefaultAsync(p => p.HuellaHash == huellaHash && p.Activo);

        return persona == null ? null : PersonaDto.From(persona);
    }

    public async Task<PersonaDto> CreateAsync(CreatePersonaRequest req, string salaId)
    {
        if (await _db.Personas.AnyAsync(p => p.NumeroDocumento == req.NumeroDocumento))
            throw new ServiceException("DUPLICATE_DOCUMENTO",
                "A persona with this document number already exists.");

        if (await _db.Personas.AnyAsync(p => p.HuellaHash == req.HuellaHash))
            throw new ServiceException("DUPLICATE_HUELLA",
                "A persona with this fingerprint hash already exists.");

        var persona = new Persona
        {
            NumeroDocumento = req.NumeroDocumento,
            Nombre = req.Nombre,
            HuellaHash = req.HuellaHash,
            Activo = true,
            FechaRegistro = DateTime.UtcNow,
            SalaOrigen = salaId
        };

        _db.Personas.Add(persona);
        _db.Cambios.Add(new Cambio
        {
            TipoCambio = "INSERTAR",
            NumeroDocumento = req.NumeroDocumento,
            FechaCambio = DateTime.UtcNow,
            CambiadoPor = salaId,
            Detalle = $"Persona registrada desde {salaId}"
        });

        await _db.SaveChangesAsync();
        return PersonaDto.From(persona);
    }

    public async Task<PersonaDto> UpdateAsync(string documento, UpdatePersonaRequest req, string salaId)
    {
        var persona = await _db.Personas
            .FirstOrDefaultAsync(p => p.NumeroDocumento == documento && p.Activo)
            ?? throw new ServiceException("NOT_FOUND", "Persona not found or inactive.");

        if (req.Nombre != null) persona.Nombre = req.Nombre;
        if (req.HuellaHash != null) persona.HuellaHash = req.HuellaHash;

        _db.Cambios.Add(new Cambio
        {
            TipoCambio = "ACTUALIZAR",
            NumeroDocumento = documento,
            PersonaId = persona.Id,
            FechaCambio = DateTime.UtcNow,
            CambiadoPor = salaId,
            Detalle = "Persona actualizada"
        });

        await _db.SaveChangesAsync();
        return PersonaDto.From(persona);
    }

    public async Task SoftDeleteAsync(string documento, string salaId)
    {
        var persona = await _db.Personas
            .FirstOrDefaultAsync(p => p.NumeroDocumento == documento)
            ?? throw new ServiceException("NOT_FOUND", "Persona not found.");

        if (!persona.Activo)
            throw new ServiceException("ALREADY_INACTIVE", "Persona is already inactive.");

        persona.Activo = false;

        _db.Cambios.Add(new Cambio
        {
            TipoCambio = "ELIMINAR",
            NumeroDocumento = documento,
            PersonaId = persona.Id,
            FechaCambio = DateTime.UtcNow,
            CambiadoPor = salaId,
            Detalle = "Persona eliminada (soft delete)"
        });

        await _db.SaveChangesAsync();
    }

    public async Task<List<PersonaDto>> GetSyncAsync(DateTime desde)
    {
        // Find all NumeroDocumentos referenced in Cambios newer than `desde`
        var documentosConCambios = await _db.Cambios
            .Where(c => c.FechaCambio > desde)
            .Select(c => c.NumeroDocumento)
            .Distinct()
            .ToListAsync();

        // Return current state of those personas (including inactive — Sala needs to know about deletions)
        var personas = await _db.Personas
            .Where(p => documentosConCambios.Contains(p.NumeroDocumento))
            .ToListAsync();

        return personas.Select(PersonaDto.From).ToList();
    }
}
```

- [ ] **Step 4: Run tests — verify they pass**

```bash
dotnet test Identitu.Central.Tests --filter "FullyQualifiedName~PersonaServiceTests"
```

Expected:
```
Passed! - Failed: 0, Passed: 10, Skipped: 0
```

- [ ] **Step 5: Commit**

```bash
git add Identitu.Central/Services/PersonaService.cs Identitu.Central.Tests/Services/PersonaServiceTests.cs
git commit -m "feat: implement PersonaService with duplicate checks, soft delete, and cambio writes"
```

---

## Task 8: PersonasController

**Files:**
- Create: `Identitu.Central/Controllers/PersonasController.cs`

- [ ] **Step 1: Create `PersonasController.cs`**

> Route ordering: `[HttpGet("sync")]` must appear **before** `[HttpGet("{documento}")]` — ASP.NET Core evaluates literal routes first, preventing "sync" from being matched as a documento value.

```csharp
// Identitu.Central/Controllers/PersonasController.cs
using Identitu.Central.DTOs;
using Identitu.Central.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Identitu.Central.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class PersonasController : ControllerBase
{
    private readonly PersonaService _personas;

    public PersonasController(PersonaService personas)
    {
        _personas = personas;
    }

    // JWT sala claim — extracted once, used in every mutating action
    private string SalaId => User.FindFirst("sala")?.Value ?? "";

    // GET /api/personas/sync?desde=2026-01-01T00:00:00Z
    // No body. Postman: add query param "desde" = "2026-01-01T00:00:00Z"
    [HttpGet("sync")]
    public async Task<IActionResult> Sync([FromQuery] DateTime desde)
    {
        if (desde == default)
            return BadRequest(new ErrorResponse
            {
                Error = "INVALID_DATE",
                Message = "Query param 'desde' is required and must be a valid UTC datetime."
            });

        var personas = await _personas.GetSyncAsync(desde);
        return Ok(personas);
    }

    // GET /api/personas/{documento}
    // No body.
    [HttpGet("{documento}")]
    public async Task<IActionResult> GetByDocumento(string documento)
    {
        var persona = await _personas.GetByDocumentoAsync(documento);
        if (persona == null)
            return NotFound(new ErrorResponse
            {
                Error = "NOT_FOUND",
                Message = "Persona not found or inactive."
            });

        return Ok(persona);
    }

    // GET /api/personas/huella/{huellaHash}
    // No body.
    [HttpGet("huella/{huellaHash}")]
    public async Task<IActionResult> GetByHuella(string huellaHash)
    {
        var persona = await _personas.GetByHuellaAsync(huellaHash);
        if (persona == null)
            return NotFound(new ErrorResponse
            {
                Error = "NOT_FOUND",
                Message = "No active persona found for this fingerprint hash."
            });

        return Ok(persona);
    }

    // POST /api/personas
    // Postman body: { "numeroDocumento": "12345678", "nombre": "Juan Perez", "huellaHash": "abc123hash" }
    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CreatePersonaRequest req)
    {
        try
        {
            var persona = await _personas.CreateAsync(req, SalaId);
            return CreatedAtAction(
                nameof(GetByDocumento),
                new { documento = persona.NumeroDocumento },
                persona);
        }
        catch (ServiceException ex)
        {
            return Conflict(new ErrorResponse { Error = ex.ErrorCode, Message = ex.Message });
        }
    }

    // PUT /api/personas/{documento}
    // Postman body: { "nombre": "Juan Perez Updated", "huellaHash": "newhash456" }
    // Both fields optional — send only what needs to change.
    [HttpPut("{documento}")]
    public async Task<IActionResult> Update(string documento, [FromBody] UpdatePersonaRequest req)
    {
        try
        {
            var persona = await _personas.UpdateAsync(documento, req, SalaId);
            return Ok(persona);
        }
        catch (ServiceException ex) when (ex.ErrorCode == "NOT_FOUND")
        {
            return NotFound(new ErrorResponse { Error = ex.ErrorCode, Message = ex.Message });
        }
    }

    // DELETE /api/personas/{documento}
    // No body.
    [HttpDelete("{documento}")]
    public async Task<IActionResult> Delete(string documento)
    {
        try
        {
            await _personas.SoftDeleteAsync(documento, SalaId);
            return NoContent();
        }
        catch (ServiceException ex) when (ex.ErrorCode == "NOT_FOUND")
        {
            return NotFound(new ErrorResponse { Error = ex.ErrorCode, Message = ex.Message });
        }
        catch (ServiceException ex) when (ex.ErrorCode == "ALREADY_INACTIVE")
        {
            return Conflict(new ErrorResponse { Error = ex.ErrorCode, Message = ex.Message });
        }
    }
}
```

- [ ] **Step 2: Build**

```bash
dotnet build Identitu.Central
```

Expected: `Build succeeded. 0 Error(s)`

- [ ] **Step 3: Commit**

```bash
git add Identitu.Central/Controllers/PersonasController.cs
git commit -m "feat: add PersonasController with all /api/personas endpoints"
```

---

## Task 9: EntradaService (TDD)

**Files:**
- Create: `Identitu.Central.Tests/Services/EntradaServiceTests.cs`
- Modify: `Identitu.Central/Services/EntradaService.cs` (replace stub)

- [ ] **Step 1: Write the failing tests**

```csharp
// Identitu.Central.Tests/Services/EntradaServiceTests.cs
using Identitu.Central.Data;
using Identitu.Central.DTOs;
using Identitu.Central.Models;
using Identitu.Central.Services;
using Microsoft.EntityFrameworkCore;

namespace Identitu.Central.Tests.Services;

public class EntradaServiceTests
{
    private static AppDbContext CreateContext() =>
        new(new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options);

    [Fact]
    public async Task ProcessEntrada_InactivePersona_AccesoFalse_PersonaNull()
    {
        using var ctx = CreateContext();
        ctx.Personas.Add(new Persona
        {
            NumeroDocumento = "12345678",
            Nombre = "Ana",
            HuellaHash = "h1",
            Activo = false,
            FechaRegistro = DateTime.UtcNow,
            SalaOrigen = "Sala1"
        });
        await ctx.SaveChangesAsync();

        var service = new EntradaService(ctx);
        var result = await service.ProcessEntradaAsync(new EntradaRequest
        {
            NumeroDocumento = "12345678",
            UltimaSincronizacionLocal = DateTime.UtcNow.AddDays(-1)
        }, "Sala1");

        Assert.False(result.Acceso);
        Assert.Null(result.Persona);
    }

    [Fact]
    public async Task ProcessEntrada_UnknownPersona_AccesoFalse()
    {
        using var ctx = CreateContext();
        var service = new EntradaService(ctx);

        var result = await service.ProcessEntradaAsync(new EntradaRequest
        {
            NumeroDocumento = "nonexistent",
            UltimaSincronizacionLocal = DateTime.UtcNow.AddDays(-1)
        }, "Sala1");

        Assert.False(result.Acceso);
        Assert.Null(result.Persona);
    }

    [Fact]
    public async Task ProcessEntrada_ActivePersona_AccesoTrue_UpdatesUltimoAcceso()
    {
        using var ctx = CreateContext();
        ctx.Personas.Add(new Persona
        {
            NumeroDocumento = "99999999",
            Nombre = "Bob",
            HuellaHash = "h2",
            Activo = true,
            FechaRegistro = DateTime.UtcNow,
            SalaOrigen = "Sala1"
        });
        await ctx.SaveChangesAsync();

        var before = DateTime.UtcNow;
        var service = new EntradaService(ctx);
        var result = await service.ProcessEntradaAsync(new EntradaRequest
        {
            NumeroDocumento = "99999999",
            UltimaSincronizacionLocal = DateTime.UtcNow.AddDays(-1)
        }, "Sala1");

        Assert.True(result.Acceso);
        Assert.NotNull(result.Persona);
        Assert.Equal("Bob", result.Persona!.Nombre);

        var persona = await ctx.Personas.FirstAsync(p => p.NumeroDocumento == "99999999");
        Assert.NotNull(persona.UltimoAcceso);
        Assert.True(persona.UltimoAcceso >= before);
    }

    [Fact]
    public async Task ProcessEntrada_LogsEntradaRecord()
    {
        using var ctx = CreateContext();
        ctx.Personas.Add(new Persona
        {
            NumeroDocumento = "11111111",
            Nombre = "Carlos",
            HuellaHash = "h3",
            Activo = true,
            FechaRegistro = DateTime.UtcNow,
            SalaOrigen = "Sala1"
        });
        await ctx.SaveChangesAsync();

        var service = new EntradaService(ctx);
        await service.ProcessEntradaAsync(new EntradaRequest
        {
            NumeroDocumento = "11111111",
            UltimaSincronizacionLocal = DateTime.UtcNow.AddDays(-1)
        }, "SalaX");

        var entrada = await ctx.Entradas.FirstOrDefaultAsync(e => e.NumeroDocumento == "11111111");
        Assert.NotNull(entrada);
        Assert.Equal("SalaX", entrada!.SalaId);
        Assert.True(entrada.Acceso);
    }

    [Fact]
    public async Task ProcessEntrada_ReturnsCambiosNewerThanSyncDate()
    {
        using var ctx = CreateContext();
        var syncDate = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);

        // One cambio BEFORE sync date — should NOT be returned
        ctx.Cambios.Add(new Cambio
        {
            TipoCambio = "INSERTAR",
            NumeroDocumento = "OLD",
            FechaCambio = new DateTime(2025, 12, 31, 0, 0, 0, DateTimeKind.Utc),
            CambiadoPor = "Sala1"
        });
        // One cambio AFTER sync date — should be returned
        ctx.Cambios.Add(new Cambio
        {
            TipoCambio = "ACTUALIZAR",
            NumeroDocumento = "NEW",
            FechaCambio = new DateTime(2026, 1, 15, 0, 0, 0, DateTimeKind.Utc),
            CambiadoPor = "Sala1"
        });
        await ctx.SaveChangesAsync();

        var service = new EntradaService(ctx);
        var result = await service.ProcessEntradaAsync(new EntradaRequest
        {
            NumeroDocumento = "nonexistent",
            UltimaSincronizacionLocal = syncDate
        }, "Sala1");

        Assert.Equal(1, result.TotalCambios);
        Assert.Equal("NEW", result.CambiosPendientes[0].NumeroDocumento);
    }
}
```

- [ ] **Step 2: Run tests — verify they fail**

```bash
dotnet test Identitu.Central.Tests --filter "FullyQualifiedName~EntradaServiceTests"
```

Expected: all 5 tests fail — stub `EntradaService` has no methods.

- [ ] **Step 3: Implement `EntradaService.cs`** (replace the stub entirely)

```csharp
// Identitu.Central/Services/EntradaService.cs
using Identitu.Central.Data;
using Identitu.Central.DTOs;
using Identitu.Central.Models;
using Microsoft.EntityFrameworkCore;

namespace Identitu.Central.Services;

public class EntradaService
{
    private readonly AppDbContext _db;

    public EntradaService(AppDbContext db)
    {
        _db = db;
    }

    public async Task<EntradaResponse> ProcessEntradaAsync(EntradaRequest req, string salaId)
    {
        // 1. Look up active persona
        var persona = await _db.Personas
            .FirstOrDefaultAsync(p => p.NumeroDocumento == req.NumeroDocumento && p.Activo);

        bool acceso = persona != null;

        // 2. Update UltimoAcceso if allowed
        if (persona != null)
            persona.UltimoAcceso = DateTime.UtcNow;

        // 3. Log entry attempt
        _db.Entradas.Add(new Entrada
        {
            NumeroDocumento = req.NumeroDocumento,
            SalaId = salaId,
            FechaEntrada = DateTime.UtcNow,
            Acceso = acceso
        });

        // 4. Save persona update + entrada in one round-trip
        await _db.SaveChangesAsync();

        // 5. Fetch pending cambios since the Sala's last sync
        var cambios = await _db.Cambios
            .Where(c => c.FechaCambio > req.UltimaSincronizacionLocal)
            .ToListAsync();

        return new EntradaResponse
        {
            Acceso = acceso,
            Persona = persona == null ? null : PersonaDto.From(persona),
            CambiosPendientes = cambios,
            TotalCambios = cambios.Count
        };
    }
}
```

- [ ] **Step 4: Run tests — verify they pass**

```bash
dotnet test Identitu.Central.Tests --filter "FullyQualifiedName~EntradaServiceTests"
```

Expected:
```
Passed! - Failed: 0, Passed: 5, Skipped: 0
```

- [ ] **Step 5: Run all tests to confirm nothing regressed**

```bash
dotnet test Identitu.Central.Tests
```

Expected:
```
Passed! - Failed: 0, Passed: 19, Skipped: 0
```

- [ ] **Step 6: Commit**

```bash
git add Identitu.Central/Services/EntradaService.cs Identitu.Central.Tests/Services/EntradaServiceTests.cs
git commit -m "feat: implement EntradaService with piggyback sync logic"
```

---

## Task 10: EntradasController

**Files:**
- Create: `Identitu.Central/Controllers/EntradasController.cs`

- [ ] **Step 1: Create `EntradasController.cs`**

```csharp
// Identitu.Central/Controllers/EntradasController.cs
using Identitu.Central.DTOs;
using Identitu.Central.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Identitu.Central.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class EntradasController : ControllerBase
{
    private readonly EntradaService _entradas;

    public EntradasController(EntradaService entradas)
    {
        _entradas = entradas;
    }

    private string SalaId => User.FindFirst("sala")?.Value ?? "";

    // POST /api/entradas
    // Postman body: { "numeroDocumento": "12345678", "ultimaSincronizacionLocal": "2026-03-29T10:00:00Z" }
    [HttpPost]
    public async Task<IActionResult> Post([FromBody] EntradaRequest req)
    {
        if (string.IsNullOrWhiteSpace(req.NumeroDocumento))
            return BadRequest(new ErrorResponse
            {
                Error = "MISSING_DOCUMENTO",
                Message = "numeroDocumento is required."
            });

        var result = await _entradas.ProcessEntradaAsync(req, SalaId);
        return Ok(result);
    }
}
```

- [ ] **Step 2: Build**

```bash
dotnet build Identitu.Central
```

Expected: `Build succeeded. 0 Error(s)`

- [ ] **Step 3: Commit**

```bash
git add Identitu.Central/Controllers/EntradasController.cs
git commit -m "feat: add EntradasController POST /api/entradas with piggyback sync"
```

---

## Task 11: EF Migrations and Database Seed

**Files:**
- Create: `Identitu.Central/Migrations/` (generated by EF tooling)

> **Prerequisite:** Install EF Core CLI tools if not already present:
> ```bash
> dotnet tool install --global dotnet-ef
> ```

- [ ] **Step 1: Create the initial schema migration**

```bash
cd /Users/giacomozoet/Documents/gistra
dotnet ef migrations add InitialCreate --project Identitu.Central
```

Expected: `Migrations/` directory created with `<timestamp>_InitialCreate.cs` and `AppDbContextModelSnapshot.cs`.

- [ ] **Step 2: Create the seed migration for SalaCredentials**

```bash
dotnet ef migrations add SeedSala1 --project Identitu.Central
```

This creates an empty migration. Open the generated file (e.g., `Identitu.Central/Migrations/<timestamp>_SeedSala1.cs`) and add the seed data in `Up()`:

```csharp
// Inside the generated SeedSala1 migration — add to the Up() method:
protected override void Up(MigrationBuilder migrationBuilder)
{
    // Generate this hash offline before running the migration:
    //   dotnet script: BCrypt.Net.BCrypt.HashPassword("your-raw-api-key-here")
    // Store the raw key in your password manager — never in the repo.
    migrationBuilder.InsertData(
        table: "SalaCredentials",
        columns: new[] { "SalaId", "ApiKeyHash", "Activo" },
        values: new object[] { "Sala1", "$2a$11$REPLACE_WITH_REAL_BCRYPT_HASH", true }
    );
}

protected override void Down(MigrationBuilder migrationBuilder)
{
    migrationBuilder.DeleteData(
        table: "SalaCredentials",
        keyColumn: "SalaId",
        keyValue: "Sala1"
    );
}
```

> **How to generate the BCrypt hash:** Run this one-liner in a temporary .NET script or test:
> ```csharp
> Console.WriteLine(BCrypt.Net.BCrypt.HashPassword("your-chosen-raw-key"));
> ```
> Copy the output (starts with `$2a$11$...`) and paste it into the migration above.

- [ ] **Step 3: Apply migrations to your MySQL database**

Ensure `ConnectionStrings__Default` env var is set (e.g., `Server=localhost;Database=identitu;User=root;Password=...`), then:

```bash
dotnet ef database update --project Identitu.Central
```

Expected:
```
Applying migration '..._InitialCreate'.
Applying migration '..._SeedSala1'.
Done.
```

- [ ] **Step 4: Commit migrations**

```bash
git add Identitu.Central/Migrations/
git commit -m "feat: add EF migrations — initial schema and Sala1 credential seed"
```

---

## Task 12: Smoke Test via Postman

No code changes. Verify the full flow end-to-end.

- [ ] **Step 1: Start the server**

```bash
Jwt__Secret="a-secret-key-at-least-32-characters-long!" \
ConnectionStrings__Default="Server=localhost;Database=identitu;User=root;Password=yourpw;" \
dotnet run --project Identitu.Central
```

Expected: `Now listening on: http://localhost:5000`

- [ ] **Step 2: Get a token**

```
POST http://localhost:5000/api/auth/token
Content-Type: application/json

{ "apiKey": "your-raw-key-from-migration", "salaId": "Sala1" }
```

Expected: `200 { "token": "eyJ..." }`

- [ ] **Step 3: Register a persona**

```
POST http://localhost:5000/api/personas
Authorization: Bearer <token from step 2>
Content-Type: application/json

{ "numeroDocumento": "12345678", "nombre": "Juan Perez", "huellaHash": "abc123hash" }
```

Expected: `201` with `PersonaDto` body including `salaOrigen: "Sala1"`.

- [ ] **Step 4: Log an entry (piggyback sync)**

```
POST http://localhost:5000/api/entradas
Authorization: Bearer <token>
Content-Type: application/json

{ "numeroDocumento": "12345678", "ultimaSincronizacionLocal": "2000-01-01T00:00:00Z" }
```

Expected: `200 { "acceso": true, "persona": { ... }, "cambiosPendientes": [...], "totalCambios": 1 }`

- [ ] **Step 5: Soft delete the persona**

```
DELETE http://localhost:5000/api/personas/12345678
Authorization: Bearer <token>
```

Expected: `204 No Content`

- [ ] **Step 6: Verify access is now denied**

```
POST http://localhost:5000/api/entradas
Authorization: Bearer <token>
Content-Type: application/json

{ "numeroDocumento": "12345678", "ultimaSincronizacionLocal": "2000-01-01T00:00:00Z" }
```

Expected: `200 { "acceso": false, "persona": null, "cambiosPendientes": [...], "totalCambios": 2 }`
