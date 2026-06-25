# Owner Stats Dashboard Implementation Plan


**Goal:** Give casino owners a Vue dashboard to log in and review, for a chosen date range, the list of access entries and the distinct visitors across all salas.

**Architecture:** Add owner authentication (new bcrypt `password_hash` on the existing `users` table) and read-only stats endpoints to the existing `Identitu.Central` .NET API, then build a separate Vue 3 + Vite SPA in `/Identitu.Dashboard` that consumes them. Owner JWTs carry a `role=owner` claim and are authorized by an `Owner` policy, kept separate from existing sala tokens.

**Tech Stack:** ASP.NET Core (.NET 10), EF Core 9 + Pomelo (MySQL), BCrypt.Net-Next, xUnit + EF InMemory; Vue 3 + Vite + TypeScript, Vue Router, Pinia, Vitest.

## Global Constraints

- Backend target framework: `net10.0`, `Nullable` enabled, `ImplicitUsings` enabled.
- All access data comes from the `controlstatics` table; `evento` holds the sala id. Only **granted** entries exist there.
- Owner = a `users` row with `rol = 1` (configurable via `Owner:Rol`, default 1).
- Owner JWTs reuse the existing `Jwt` issuer/audience/secret; they differ only by a `role=owner` claim. Token lifetime 8h (match existing).
- Errors use the existing `ErrorResponse` shape: `{ "error": "CODE", "message": "..." }`.
- Frontend dev origin is `http://localhost:5173`; it talks to the API via a Vite `/api` proxy.
- Spec: `docs/design/specs/2026-06-25-owner-stats-dashboard-design.md`.

---

## File Structure

**Backend (`Identitu.Central`):**
- `Models/SystemUser.cs` — add `PasswordHash` (`password_hash`, nullable).
- `Data/AppDbContext.cs` — map the new column (no behavior change beyond the property).
- `Migrations/*_AddUserPasswordHash.cs` — generated.
- `Services/OwnerAuthService.cs` (new) — owner login + first-login set-password + owner JWT.
- `Services/OwnerLoginResult.cs` (new) — result type for login outcomes.
- `Services/StatsService.cs` (new) — entries/visitors/salas queries over `controlstatics`.
- `DTOs/OwnerLoginRequest.cs`, `OwnerTokenResponse.cs`, `SetPasswordRequest.cs` (new).
- `DTOs/EntryDto.cs`, `EntriesPage.cs`, `VisitorDto.cs` (new).
- `Controllers/AuthController.cs` — add owner login + set-password endpoints.
- `Controllers/StatsController.cs` (new) — entries/visitors/salas endpoints under the `Owner` policy.
- `Program.cs` — register services, add `Owner` authorization policy, add CORS.
- Docs: `README.md`, `docs/overview.html`, `docs/overview.es.html`, `docs/api-tests.html`, `docs/api-tests.es.html`, `.postman/Identitu.Central.postman_collection.json`.

**Backend tests (`Identitu.Central.Tests`):**
- Delete: `Services/PersonaServiceTests.cs`, `Services/EntradaServiceTests.cs`, `Services/AuthServiceTests.cs` (stale; reference removed schema).
- `Services/OwnerAuthServiceTests.cs` (new), `Services/StatsServiceTests.cs` (new).

**Frontend (`/Identitu.Dashboard`):**
- `package.json`, `vite.config.ts`, `tsconfig*.json`, `index.html`, `src/main.ts`, `src/App.vue`.
- `src/router/index.ts`, `src/stores/auth.ts`, `src/api/client.ts`.
- `src/views/LoginView.vue`, `src/views/DashboardView.vue`.
- `src/components/DateRangePicker.vue`, `EntriesTable.vue`, `VisitorsTable.vue`.
- `src/stores/auth.test.ts`, `src/components/EntriesTable.test.ts`.

---

## Task 1: Restore a green backend test baseline

The test project does not compile — three test files reference the removed `Persona`/`Cambio`/`PersonaService`/`SalaCredentials` schema. Delete them so we can add and run new tests.

**Files:**
- Delete: `Identitu.Central.Tests/Services/PersonaServiceTests.cs`
- Delete: `Identitu.Central.Tests/Services/EntradaServiceTests.cs`
- Delete: `Identitu.Central.Tests/Services/AuthServiceTests.cs`

- [ ] **Step 1: Delete the stale test files**

```bash
cd /Users/giacomozoet/Developer/gistra
git rm Identitu.Central.Tests/Services/PersonaServiceTests.cs \
       Identitu.Central.Tests/Services/EntradaServiceTests.cs \
       Identitu.Central.Tests/Services/AuthServiceTests.cs
```

- [ ] **Step 2: Verify the solution builds**

Run: `dotnet build Identitu.slnx -v q --nologo`
Expected: `Build succeeded.` `0 Error(s)`.

- [ ] **Step 3: Verify tests run (zero tests is fine)**

Run: `dotnet test Identitu.slnx --nologo`
Expected: build succeeds; test run reports `Passed!` with 0 failed (0 tests total is acceptable).

- [ ] **Step 4: Commit**

```bash
git commit -m "test: remove stale tests for removed Persona/Cambio schema"
```

---

## Task 2: Add `password_hash` to the users table

**Files:**
- Modify: `Identitu.Central/Models/SystemUser.cs`
- Test: `Identitu.Central.Tests/Services/SystemUserSchemaTests.cs` (new)
- Generated: `Identitu.Central/Migrations/*_AddUserPasswordHash.cs`

**Interfaces:**
- Produces: `SystemUser.PasswordHash` (`string?`, column `password_hash`), consumed by Task 3.

- [ ] **Step 1: Write the failing test**

Create `Identitu.Central.Tests/Services/SystemUserSchemaTests.cs`:

```csharp
using Identitu.Central.Data;
using Identitu.Central.Models;
using Microsoft.EntityFrameworkCore;

namespace Identitu.Central.Tests.Services;

public class SystemUserSchemaTests
{
    private static AppDbContext CreateContext() =>
        new(new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options);

    [Fact]
    public async Task PasswordHash_PersistsAndDefaultsToNull()
    {
        using var ctx = CreateContext();
        ctx.SystemUsers.Add(new SystemUser { Login = "admin", Rol = 1 });
        await ctx.SaveChangesAsync();

        var loaded = await ctx.SystemUsers.SingleAsync(u => u.Login == "admin");
        Assert.Null(loaded.PasswordHash);

        loaded.PasswordHash = "hash";
        await ctx.SaveChangesAsync();
        Assert.Equal("hash", (await ctx.SystemUsers.SingleAsync(u => u.Login == "admin")).PasswordHash);
    }
}
```

- [ ] **Step 2: Run the test to verify it fails**

Run: `dotnet test Identitu.slnx --nologo`
Expected: FAIL — `SystemUser` has no `PasswordHash` member (compile error).

- [ ] **Step 3: Add the property**

In `Identitu.Central/Models/SystemUser.cs`, add after the `Code` property:

```csharp
    [Column("password_hash")]
    public string? PasswordHash { get; set; }
```

- [ ] **Step 4: Run the test to verify it passes**

Run: `dotnet test Identitu.slnx --nologo`
Expected: PASS.

- [ ] **Step 5: Scaffold the EF migration**

Pomelo's design-time factory uses a fixed server version, so this needs no live database.

Run:
```bash
IDENTITU_DESIGN_CS="Server=localhost;Database=identitu_design;User=root;Password=root;" \
dotnet ef migrations add AddUserPasswordHash --project Identitu.Central
```
Expected: a new file `Identitu.Central/Migrations/<timestamp>_AddUserPasswordHash.cs` whose `Up` calls `migrationBuilder.AddColumn<string>(name: "password_hash", table: "users", nullable: true)`.

> Applying it to a real DB (`dotnet ef database update`) requires a running MySQL and is a deploy step, not part of this task.

- [ ] **Step 6: Commit**

```bash
git add Identitu.Central/Models/SystemUser.cs \
        Identitu.Central/Migrations/ \
        Identitu.Central.Tests/Services/SystemUserSchemaTests.cs
git commit -m "feat: add nullable password_hash to users table"
```

---

## Task 3: OwnerAuthService — login and first-login set-password

**Files:**
- Create: `Identitu.Central/Services/OwnerLoginResult.cs`
- Create: `Identitu.Central/Services/OwnerAuthService.cs`
- Test: `Identitu.Central.Tests/Services/OwnerAuthServiceTests.cs`

**Interfaces:**
- Consumes: `SystemUser.PasswordHash` (Task 2); `JwtConfig` (existing, in `Services/JwtConfig.cs`).
- Produces:
  - `enum OwnerLoginStatus { Success, InvalidCredentials, PasswordNotSet }`
  - `OwnerLoginResult { OwnerLoginStatus Status; string? Token; }`
  - `OwnerAuthService.LoginAsync(string login, string password) -> Task<OwnerLoginResult>`
  - `OwnerAuthService.SetPasswordAsync(string login, string newPassword) -> Task<bool>`
  - consumed by Task 4.

- [ ] **Step 1: Write the result type**

Create `Identitu.Central/Services/OwnerLoginResult.cs`:

```csharp
namespace Identitu.Central.Services;

public enum OwnerLoginStatus { Success, InvalidCredentials, PasswordNotSet }

public class OwnerLoginResult
{
    public OwnerLoginStatus Status { get; init; }
    public string? Token { get; init; }

    public static readonly OwnerLoginResult InvalidCredentials =
        new() { Status = OwnerLoginStatus.InvalidCredentials };
    public static readonly OwnerLoginResult PasswordNotSet =
        new() { Status = OwnerLoginStatus.PasswordNotSet };
    public static OwnerLoginResult Success(string token) =>
        new() { Status = OwnerLoginStatus.Success, Token = token };
}
```

- [ ] **Step 2: Write the failing tests**

Create `Identitu.Central.Tests/Services/OwnerAuthServiceTests.cs`:

```csharp
using Identitu.Central.Data;
using Identitu.Central.Models;
using Identitu.Central.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;

namespace Identitu.Central.Tests.Services;

public class OwnerAuthServiceTests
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

    private static IConfiguration Config() =>
        new ConfigurationBuilder().AddInMemoryCollection().Build();

    private static OwnerAuthService Service(AppDbContext ctx) =>
        new(ctx, JwtOptions(), Config());

    [Fact]
    public async Task Login_ValidOwner_ReturnsSuccessWithToken()
    {
        using var ctx = CreateContext();
        ctx.SystemUsers.Add(new SystemUser
        {
            Login = "admin", Rol = 1,
            PasswordHash = BCrypt.Net.BCrypt.HashPassword("pw")
        });
        await ctx.SaveChangesAsync();

        var result = await Service(ctx).LoginAsync("admin", "pw");

        Assert.Equal(OwnerLoginStatus.Success, result.Status);
        Assert.False(string.IsNullOrEmpty(result.Token));
    }

    [Fact]
    public async Task Login_WrongPassword_ReturnsInvalidCredentials()
    {
        using var ctx = CreateContext();
        ctx.SystemUsers.Add(new SystemUser
        {
            Login = "admin", Rol = 1,
            PasswordHash = BCrypt.Net.BCrypt.HashPassword("pw")
        });
        await ctx.SaveChangesAsync();

        var result = await Service(ctx).LoginAsync("admin", "nope");

        Assert.Equal(OwnerLoginStatus.InvalidCredentials, result.Status);
    }

    [Fact]
    public async Task Login_NonOwnerRol_ReturnsInvalidCredentials()
    {
        using var ctx = CreateContext();
        ctx.SystemUsers.Add(new SystemUser
        {
            Login = "caja", Rol = 2,
            PasswordHash = BCrypt.Net.BCrypt.HashPassword("pw")
        });
        await ctx.SaveChangesAsync();

        var result = await Service(ctx).LoginAsync("caja", "pw");

        Assert.Equal(OwnerLoginStatus.InvalidCredentials, result.Status);
    }

    [Fact]
    public async Task Login_NullHash_ReturnsPasswordNotSet()
    {
        using var ctx = CreateContext();
        ctx.SystemUsers.Add(new SystemUser { Login = "admin", Rol = 1, PasswordHash = null });
        await ctx.SaveChangesAsync();

        var result = await Service(ctx).LoginAsync("admin", "anything");

        Assert.Equal(OwnerLoginStatus.PasswordNotSet, result.Status);
    }

    [Fact]
    public async Task SetPassword_WhenNull_SetsHashAndAllowsLogin()
    {
        using var ctx = CreateContext();
        ctx.SystemUsers.Add(new SystemUser { Login = "admin", Rol = 1, PasswordHash = null });
        await ctx.SaveChangesAsync();

        var ok = await Service(ctx).SetPasswordAsync("admin", "newpw");
        Assert.True(ok);

        var login = await Service(ctx).LoginAsync("admin", "newpw");
        Assert.Equal(OwnerLoginStatus.Success, login.Status);
    }

    [Fact]
    public async Task SetPassword_WhenAlreadySet_ReturnsFalse()
    {
        using var ctx = CreateContext();
        ctx.SystemUsers.Add(new SystemUser
        {
            Login = "admin", Rol = 1,
            PasswordHash = BCrypt.Net.BCrypt.HashPassword("pw")
        });
        await ctx.SaveChangesAsync();

        var ok = await Service(ctx).SetPasswordAsync("admin", "newpw");
        Assert.False(ok);
    }
}
```

- [ ] **Step 3: Run the tests to verify they fail**

Run: `dotnet test Identitu.slnx --nologo`
Expected: FAIL — `OwnerAuthService` does not exist (compile error).

- [ ] **Step 4: Implement the service**

Create `Identitu.Central/Services/OwnerAuthService.cs`:

```csharp
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Identitu.Central.Data;
using Identitu.Central.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace Identitu.Central.Services;

public class OwnerAuthService
{
    private readonly AppDbContext _db;
    private readonly JwtConfig _jwt;
    private readonly int _ownerRol;

    public OwnerAuthService(AppDbContext db, IOptions<JwtConfig> jwt, IConfiguration config)
    {
        _db = db;
        _jwt = jwt.Value;
        _ownerRol = config.GetValue<int?>("Owner:Rol") ?? 1;
    }

    public async Task<OwnerLoginResult> LoginAsync(string login, string password)
    {
        var user = await _db.SystemUsers
            .FirstOrDefaultAsync(u => u.Login == login && u.Rol == _ownerRol);

        if (user == null)
            return OwnerLoginResult.InvalidCredentials;
        if (string.IsNullOrEmpty(user.PasswordHash))
            return OwnerLoginResult.PasswordNotSet;
        if (!BCrypt.Net.BCrypt.Verify(password, user.PasswordHash))
            return OwnerLoginResult.InvalidCredentials;

        return OwnerLoginResult.Success(GenerateToken(user));
    }

    public async Task<bool> SetPasswordAsync(string login, string newPassword)
    {
        var user = await _db.SystemUsers
            .FirstOrDefaultAsync(u => u.Login == login && u.Rol == _ownerRol);

        if (user == null || !string.IsNullOrEmpty(user.PasswordHash))
            return false;

        user.PasswordHash = BCrypt.Net.BCrypt.HashPassword(newPassword);
        await _db.SaveChangesAsync();
        return true;
    }

    private string GenerateToken(SystemUser user)
    {
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_jwt.Secret));
        var signingCredentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

        var claims = new[]
        {
            new Claim(JwtRegisteredClaimNames.Sub, user.Login),
            new Claim("role", "owner"),
            new Claim("name", user.Nombre)
        };

        var token = new JwtSecurityToken(
            issuer: _jwt.Issuer,
            audience: _jwt.Audience,
            claims: claims,
            expires: DateTime.UtcNow.AddHours(8),
            signingCredentials: signingCredentials);

        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}
```

- [ ] **Step 5: Run the tests to verify they pass**

Run: `dotnet test Identitu.slnx --nologo`
Expected: PASS (all 6 OwnerAuthService tests + Task 2 test).

- [ ] **Step 6: Commit**

```bash
git add Identitu.Central/Services/OwnerLoginResult.cs \
        Identitu.Central/Services/OwnerAuthService.cs \
        Identitu.Central.Tests/Services/OwnerAuthServiceTests.cs
git commit -m "feat: add OwnerAuthService for owner login and first-login set-password"
```

---

## Task 4: Owner auth endpoints + Owner authorization policy

**Files:**
- Create: `Identitu.Central/DTOs/OwnerLoginRequest.cs`, `OwnerTokenResponse.cs`, `SetPasswordRequest.cs`
- Modify: `Identitu.Central/Controllers/AuthController.cs`
- Modify: `Identitu.Central/Program.cs`

**Interfaces:**
- Consumes: `OwnerAuthService` (Task 3).
- Produces: HTTP endpoints `POST /api/auth/owner/login`, `POST /api/auth/owner/set-password`; an `"Owner"` authorization policy consumed by Task 6.

- [ ] **Step 1: Create the DTOs**

Create `Identitu.Central/DTOs/OwnerLoginRequest.cs`:

```csharp
namespace Identitu.Central.DTOs;

public class OwnerLoginRequest
{
    public string Login { get; set; } = "";
    public string Password { get; set; } = "";
}
```

Create `Identitu.Central/DTOs/OwnerTokenResponse.cs`:

```csharp
namespace Identitu.Central.DTOs;

public class OwnerTokenResponse
{
    public string Token { get; set; } = "";
}
```

Create `Identitu.Central/DTOs/SetPasswordRequest.cs`:

```csharp
namespace Identitu.Central.DTOs;

public class SetPasswordRequest
{
    public string Login { get; set; } = "";
    public string NewPassword { get; set; } = "";
}
```

- [ ] **Step 2: Add the endpoints to AuthController**

In `Identitu.Central/Controllers/AuthController.cs`, inject `OwnerAuthService` and add the endpoints. Replace the constructor and add methods so the class reads:

```csharp
using Identitu.Central.DTOs;
using Identitu.Central.Services;
using Microsoft.AspNetCore.Mvc;

namespace Identitu.Central.Controllers;

[ApiController]
[Route("api/[controller]")]
public class AuthController : ControllerBase
{
    private readonly AuthService _auth;
    private readonly OwnerAuthService _ownerAuth;

    public AuthController(AuthService auth, OwnerAuthService ownerAuth)
    {
        _auth = auth;
        _ownerAuth = ownerAuth;
    }

    // POST /api/auth/token  (existing sala auth)
    [HttpPost("token")]
    public IActionResult Token([FromBody] TokenRequest req)
    {
        var token = _auth.ValidateAndGenerateToken(req.SalaId, req.ApiKey);

        if (token == null)
            return Unauthorized(new ErrorResponse
            {
                Error = "INVALID_CREDENTIALS",
                Message = "Invalid sala ID or API key."
            });

        return Ok(new TokenResponse { Token = token });
    }

    // POST /api/auth/owner/login
    [HttpPost("owner/login")]
    public async Task<IActionResult> OwnerLogin([FromBody] OwnerLoginRequest req)
    {
        var result = await _ownerAuth.LoginAsync(req.Login, req.Password);
        return result.Status switch
        {
            OwnerLoginStatus.Success =>
                Ok(new OwnerTokenResponse { Token = result.Token! }),
            OwnerLoginStatus.PasswordNotSet =>
                Conflict(new ErrorResponse
                {
                    Error = "PASSWORD_NOT_SET",
                    Message = "No password set for this account. Set one via /api/auth/owner/set-password."
                }),
            _ =>
                Unauthorized(new ErrorResponse
                {
                    Error = "INVALID_CREDENTIALS",
                    Message = "Invalid login or password."
                })
        };
    }

    // POST /api/auth/owner/set-password  (first-login bootstrap only)
    [HttpPost("owner/set-password")]
    public async Task<IActionResult> OwnerSetPassword([FromBody] SetPasswordRequest req)
    {
        var ok = await _ownerAuth.SetPasswordAsync(req.Login, req.NewPassword);
        if (!ok)
            return Conflict(new ErrorResponse
            {
                Error = "PASSWORD_ALREADY_SET",
                Message = "Password is already set or the account is not an owner."
            });

        return NoContent();
    }
}
```

> Note: `ErrorResponse`, `TokenRequest`, and `TokenResponse` already exist in `DTOs/`.

- [ ] **Step 3: Register the service and the Owner policy in Program.cs**

In `Identitu.Central/Program.cs`, replace `builder.Services.AddAuthorization();` with:

```csharp
builder.Services.AddAuthorization(options =>
{
    options.AddPolicy("Owner", policy => policy.RequireClaim("role", "owner"));
});
```

And in the service-registration block (next to `AddScoped<AccessService>()`), add:

```csharp
builder.Services.AddScoped<OwnerAuthService>();
```

- [ ] **Step 4: Verify the build**

Run: `dotnet build Identitu.slnx -v q --nologo`
Expected: `Build succeeded.` `0 Error(s)`.

- [ ] **Step 5: Commit**

```bash
git add Identitu.Central/DTOs/OwnerLoginRequest.cs \
        Identitu.Central/DTOs/OwnerTokenResponse.cs \
        Identitu.Central/DTOs/SetPasswordRequest.cs \
        Identitu.Central/Controllers/AuthController.cs \
        Identitu.Central/Program.cs
git commit -m "feat: add owner login/set-password endpoints and Owner auth policy"
```

---

## Task 5: StatsService — entries, visitors, salas

**Files:**
- Create: `Identitu.Central/DTOs/EntryDto.cs`, `EntriesPage.cs`, `VisitorDto.cs`
- Create: `Identitu.Central/Services/StatsService.cs`
- Test: `Identitu.Central.Tests/Services/StatsServiceTests.cs`

**Interfaces:**
- Consumes: `AppDbContext.ControlStatics` (existing).
- Produces:
  - `EntryDto { long Id; DateTime Fecha; string Code; string Name; string Surname; string Sala; string TipoDocumento; string Tipo; }`
  - `EntriesPage { int Total; int Page; int PageSize; List<EntryDto> Items; }`
  - `VisitorDto { string Code; string Name; string Surname; int EntryCount; DateTime FirstSeen; DateTime LastSeen; }`
  - `StatsService.GetEntriesAsync(DateTime from, DateTime to, string? sala, int page, int pageSize) -> Task<EntriesPage>`
  - `StatsService.GetVisitorsAsync(DateTime from, DateTime to, string? sala) -> Task<List<VisitorDto>>`
  - `StatsService.GetSalasAsync() -> Task<List<string>>`
  - consumed by Task 6.

- [ ] **Step 1: Create the DTOs**

Create `Identitu.Central/DTOs/EntryDto.cs`:

```csharp
namespace Identitu.Central.DTOs;

public class EntryDto
{
    public long Id { get; set; }
    public DateTime Fecha { get; set; }
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public string Surname { get; set; } = "";
    public string Sala { get; set; } = "";
    public string TipoDocumento { get; set; } = "";
    public string Tipo { get; set; } = "";
}
```

Create `Identitu.Central/DTOs/EntriesPage.cs`:

```csharp
namespace Identitu.Central.DTOs;

public class EntriesPage
{
    public int Total { get; set; }
    public int Page { get; set; }
    public int PageSize { get; set; }
    public List<EntryDto> Items { get; set; } = new();
}
```

Create `Identitu.Central/DTOs/VisitorDto.cs`:

```csharp
namespace Identitu.Central.DTOs;

public class VisitorDto
{
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public string Surname { get; set; } = "";
    public int EntryCount { get; set; }
    public DateTime FirstSeen { get; set; }
    public DateTime LastSeen { get; set; }
}
```

- [ ] **Step 2: Write the failing tests**

Create `Identitu.Central.Tests/Services/StatsServiceTests.cs`:

```csharp
using Identitu.Central.Data;
using Identitu.Central.Models;
using Identitu.Central.Services;
using Microsoft.EntityFrameworkCore;

namespace Identitu.Central.Tests.Services;

public class StatsServiceTests
{
    private static AppDbContext CreateContext() =>
        new(new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options);

    private static ControlStatic Entry(string code, DateTime fecha, string sala, string name = "N", string surname = "S") =>
        new() { Code = code, Fecha = fecha, Evento = sala, Name = name, Surname = surname };

    [Fact]
    public async Task GetEntries_FiltersByDateRangeInclusive()
    {
        using var ctx = CreateContext();
        ctx.ControlStatics.AddRange(
            Entry("a", new DateTime(2026, 1, 1), "Sala1"),
            Entry("b", new DateTime(2026, 1, 5), "Sala1"),
            Entry("c", new DateTime(2026, 1, 10), "Sala1"));
        await ctx.SaveChangesAsync();

        var page = await new StatsService(ctx).GetEntriesAsync(
            new DateTime(2026, 1, 1), new DateTime(2026, 1, 5), null, 1, 50);

        Assert.Equal(2, page.Total);
        Assert.Equal(2, page.Items.Count);
    }

    [Fact]
    public async Task GetEntries_FiltersBySalaAndOrdersNewestFirst()
    {
        using var ctx = CreateContext();
        ctx.ControlStatics.AddRange(
            Entry("a", new DateTime(2026, 1, 1), "Sala1"),
            Entry("b", new DateTime(2026, 1, 2), "Sala2"),
            Entry("c", new DateTime(2026, 1, 3), "Sala1"));
        await ctx.SaveChangesAsync();

        var page = await new StatsService(ctx).GetEntriesAsync(
            new DateTime(2026, 1, 1), new DateTime(2026, 1, 31), "Sala1", 1, 50);

        Assert.Equal(2, page.Total);
        Assert.Equal("c", page.Items[0].Code); // newest first
        Assert.Equal("Sala1", page.Items[0].Sala);
    }

    [Fact]
    public async Task GetEntries_Paginates()
    {
        using var ctx = CreateContext();
        for (int i = 0; i < 5; i++)
            ctx.ControlStatics.Add(Entry($"u{i}", new DateTime(2026, 1, 1).AddMinutes(i), "Sala1"));
        await ctx.SaveChangesAsync();

        var page2 = await new StatsService(ctx).GetEntriesAsync(
            new DateTime(2026, 1, 1), new DateTime(2026, 1, 2), null, 2, 2);

        Assert.Equal(5, page2.Total);
        Assert.Equal(2, page2.Page);
        Assert.Equal(2, page2.Items.Count);
    }

    [Fact]
    public async Task GetVisitors_GroupsByCodeWithCountsAndBounds()
    {
        using var ctx = CreateContext();
        ctx.ControlStatics.AddRange(
            Entry("a", new DateTime(2026, 1, 1, 9, 0, 0), "Sala1"),
            Entry("a", new DateTime(2026, 1, 3, 9, 0, 0), "Sala1"),
            Entry("b", new DateTime(2026, 1, 2, 9, 0, 0), "Sala1"));
        await ctx.SaveChangesAsync();

        var visitors = await new StatsService(ctx).GetVisitorsAsync(
            new DateTime(2026, 1, 1), new DateTime(2026, 1, 31), null);

        Assert.Equal(2, visitors.Count);
        var a = visitors.Single(v => v.Code == "a");
        Assert.Equal(2, a.EntryCount);
        Assert.Equal(new DateTime(2026, 1, 1, 9, 0, 0), a.FirstSeen);
        Assert.Equal(new DateTime(2026, 1, 3, 9, 0, 0), a.LastSeen);
    }

    [Fact]
    public async Task GetSalas_ReturnsDistinctSortedEventos()
    {
        using var ctx = CreateContext();
        ctx.ControlStatics.AddRange(
            Entry("a", new DateTime(2026, 1, 1), "Sala2"),
            Entry("b", new DateTime(2026, 1, 1), "Sala1"),
            Entry("c", new DateTime(2026, 1, 1), "Sala1"));
        await ctx.SaveChangesAsync();

        var salas = await new StatsService(ctx).GetSalasAsync();

        Assert.Equal(new[] { "Sala1", "Sala2" }, salas);
    }
}
```

- [ ] **Step 3: Run the tests to verify they fail**

Run: `dotnet test Identitu.slnx --nologo`
Expected: FAIL — `StatsService` does not exist (compile error).

- [ ] **Step 4: Implement StatsService**

Create `Identitu.Central/Services/StatsService.cs`:

```csharp
using Identitu.Central.Data;
using Identitu.Central.DTOs;
using Microsoft.EntityFrameworkCore;

namespace Identitu.Central.Services;

public class StatsService
{
    private readonly AppDbContext _db;

    public StatsService(AppDbContext db) => _db = db;

    public async Task<EntriesPage> GetEntriesAsync(
        DateTime from, DateTime to, string? sala, int page, int pageSize)
    {
        var query = _db.ControlStatics.Where(c => c.Fecha >= from && c.Fecha <= to);
        if (!string.IsNullOrWhiteSpace(sala))
            query = query.Where(c => c.Evento == sala);

        var total = await query.CountAsync();

        var items = await query
            .OrderByDescending(c => c.Fecha)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(c => new EntryDto
            {
                Id = c.Id,
                Fecha = c.Fecha,
                Code = c.Code,
                Name = c.Name,
                Surname = c.Surname,
                Sala = c.Evento,
                TipoDocumento = c.TipoDocumento,
                Tipo = c.Tipo
            })
            .ToListAsync();

        return new EntriesPage { Total = total, Page = page, PageSize = pageSize, Items = items };
    }

    public async Task<List<VisitorDto>> GetVisitorsAsync(DateTime from, DateTime to, string? sala)
    {
        var query = _db.ControlStatics.Where(c => c.Fecha >= from && c.Fecha <= to);
        if (!string.IsNullOrWhiteSpace(sala))
            query = query.Where(c => c.Evento == sala);

        return await query
            .GroupBy(c => c.Code)
            .Select(g => new VisitorDto
            {
                Code = g.Key,
                Name = g.Max(x => x.Name),
                Surname = g.Max(x => x.Surname),
                EntryCount = g.Count(),
                FirstSeen = g.Min(x => x.Fecha),
                LastSeen = g.Max(x => x.Fecha)
            })
            .OrderByDescending(v => v.EntryCount)
            .ToListAsync();
    }

    public async Task<List<string>> GetSalasAsync() =>
        await _db.ControlStatics
            .Select(c => c.Evento)
            .Distinct()
            .OrderBy(e => e)
            .ToListAsync();
}
```

- [ ] **Step 5: Run the tests to verify they pass**

Run: `dotnet test Identitu.slnx --nologo`
Expected: PASS (all StatsService tests).

- [ ] **Step 6: Commit**

```bash
git add Identitu.Central/DTOs/EntryDto.cs \
        Identitu.Central/DTOs/EntriesPage.cs \
        Identitu.Central/DTOs/VisitorDto.cs \
        Identitu.Central/Services/StatsService.cs \
        Identitu.Central.Tests/Services/StatsServiceTests.cs
git commit -m "feat: add StatsService for entries, visitors, and salas queries"
```

---

## Task 6: StatsController + CORS

**Files:**
- Create: `Identitu.Central/Controllers/StatsController.cs`
- Modify: `Identitu.Central/Program.cs`

**Interfaces:**
- Consumes: `StatsService` (Task 5); `"Owner"` policy (Task 4).
- Produces: `GET /api/stats/entries`, `GET /api/stats/visitors`, `GET /api/stats/salas` (all require an owner token).

- [ ] **Step 1: Create the controller**

Create `Identitu.Central/Controllers/StatsController.cs`:

```csharp
using Identitu.Central.DTOs;
using Identitu.Central.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Identitu.Central.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize(Policy = "Owner")]
public class StatsController : ControllerBase
{
    private const int MaxPageSize = 200;
    private readonly StatsService _stats;

    public StatsController(StatsService stats) => _stats = stats;

    // GET /api/stats/entries?from=&to=&sala=&page=&pageSize=
    [HttpGet("entries")]
    public async Task<IActionResult> Entries(
        [FromQuery] DateTime? from, [FromQuery] DateTime? to,
        [FromQuery] string? sala, [FromQuery] int page = 1, [FromQuery] int pageSize = 50)
    {
        if (from == null || to == null)
            return BadRequest(new ErrorResponse { Error = "MISSING_RANGE", Message = "from and to are required." });
        if (to < from)
            return BadRequest(new ErrorResponse { Error = "INVALID_RANGE", Message = "to must be on or after from." });

        page = page < 1 ? 1 : page;
        pageSize = pageSize < 1 ? 1 : Math.Min(pageSize, MaxPageSize);

        var result = await _stats.GetEntriesAsync(from.Value, to.Value, sala, page, pageSize);
        return Ok(result);
    }

    // GET /api/stats/visitors?from=&to=&sala=
    [HttpGet("visitors")]
    public async Task<IActionResult> Visitors(
        [FromQuery] DateTime? from, [FromQuery] DateTime? to, [FromQuery] string? sala)
    {
        if (from == null || to == null)
            return BadRequest(new ErrorResponse { Error = "MISSING_RANGE", Message = "from and to are required." });
        if (to < from)
            return BadRequest(new ErrorResponse { Error = "INVALID_RANGE", Message = "to must be on or after from." });

        var result = await _stats.GetVisitorsAsync(from.Value, to.Value, sala);
        return Ok(result);
    }

    // GET /api/stats/salas
    [HttpGet("salas")]
    public async Task<IActionResult> Salas()
    {
        var result = await _stats.GetSalasAsync();
        return Ok(result);
    }
}
```

- [ ] **Step 2: Register StatsService and CORS in Program.cs**

In `Identitu.Central/Program.cs`, add next to the other `AddScoped` calls:

```csharp
builder.Services.AddScoped<StatsService>();
```

Add a CORS policy right after `builder.Services.AddControllers();`:

```csharp
builder.Services.AddCors(options =>
{
    options.AddPolicy("Dashboard", policy =>
        policy.WithOrigins("http://localhost:5173")
              .AllowAnyHeader()
              .AllowAnyMethod());
});
```

In the middleware section, add `app.UseCors("Dashboard");` immediately before `app.UseAuthentication();`:

```csharp
app.UseCors("Dashboard");
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();
```

- [ ] **Step 3: Verify the build and full test run**

Run: `dotnet build Identitu.slnx -v q --nologo`
Expected: `Build succeeded.` `0 Error(s)`.

Run: `dotnet test Identitu.slnx --nologo`
Expected: PASS, all tests green.

- [ ] **Step 4: Manual smoke check (optional but recommended)**

Start the API with a seeded owner password, then:
```bash
# set a password (bootstrap), then log in
curl -s -X POST http://localhost:5000/api/auth/owner/set-password \
  -H 'Content-Type: application/json' -d '{"login":"admin","newPassword":"pw"}' -i | head -1
# expect HTTP/1.1 204

TOKEN=$(curl -s -X POST http://localhost:5000/api/auth/owner/login \
  -H 'Content-Type: application/json' -d '{"login":"admin","password":"pw"}' | sed 's/.*"token":"\([^"]*\)".*/\1/')

curl -s "http://localhost:5000/api/stats/entries?from=2026-01-01&to=2026-12-31&page=1&pageSize=5" \
  -H "Authorization: Bearer $TOKEN"
# expect a JSON page; without the header expect 401
```

- [ ] **Step 5: Commit**

```bash
git add Identitu.Central/Controllers/StatsController.cs Identitu.Central/Program.cs
git commit -m "feat: add stats endpoints (entries/visitors/salas) with CORS for the dashboard"
```

---

## Task 7: Update backend documentation

There is no Swagger; these hand-maintained docs are the source of truth and must reflect the new endpoints.

**Files:**
- Modify: `README.md`
- Modify: `docs/overview.html`, `docs/overview.es.html`
- Modify: `docs/api-tests.html`, `docs/api-tests.es.html`
- Modify: `.postman/Identitu.Central.postman_collection.json`

- [ ] **Step 1: Update README API section**

In `README.md`, under `## API`, add an **Owner Auth** subsection and a **Stats** subsection:

```markdown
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
```
```

- [ ] **Step 2: Update the bilingual overview docs**

Read `docs/overview.html`, find the endpoint/API listing section, and add the Owner Auth + Stats endpoints in the same HTML structure/style used by the existing entries. Mirror the same additions, translated to Spanish, in `docs/overview.es.html`.

Run to confirm the anchor section exists first:
`grep -n "api/auth\|api/entradas\|Endpoints\|endpoint" docs/overview.html`

- [ ] **Step 3: Update the bilingual api-tests docs**

In `docs/api-tests.html`, add test rows/sections for the three stats endpoints and the two owner-auth endpoints, following the existing markup pattern. Mirror in Spanish in `docs/api-tests.es.html`.

Confirm the pattern first:
`grep -n "api/auth\|api/personas\|api/entradas" docs/api-tests.html`

- [ ] **Step 4: Update the Postman collection**

In `.postman/Identitu.Central.postman_collection.json`, add requests for:
- `POST {{baseUrl}}/api/auth/owner/login`
- `POST {{baseUrl}}/api/auth/owner/set-password`
- `GET {{baseUrl}}/api/stats/entries?from=&to=&page=1&pageSize=50` (Bearer `{{token}}`)
- `GET {{baseUrl}}/api/stats/visitors?from=&to=` (Bearer `{{token}}`)
- `GET {{baseUrl}}/api/stats/salas` (Bearer `{{token}}`)

Follow the existing item shape (name, request.method, header, url.raw/host/path) used by the current requests. Validate JSON after editing:
`python3 -m json.tool .postman/Identitu.Central.postman_collection.json > /dev/null && echo OK`

- [ ] **Step 5: Commit**

```bash
git add README.md docs/overview.html docs/overview.es.html \
        docs/api-tests.html docs/api-tests.es.html \
        .postman/Identitu.Central.postman_collection.json
git commit -m "docs: document owner auth and stats endpoints"
```

---

## Task 8: Scaffold the Vue dashboard

**Files:**
- Create: `/Identitu.Dashboard/` (Vite project), `vite.config.ts`, `src/router/index.ts`, `src/App.vue`, `src/main.ts`

**Interfaces:**
- Produces: a runnable Vue 3 + TS app with Router + Pinia and a `/api` dev proxy, consumed by Tasks 9-11.

- [ ] **Step 1: Scaffold the Vite project**

```bash
cd /Users/giacomozoet/Developer/gistra
npm create vite@latest Identitu.Dashboard -- --template vue-ts
cd Identitu.Dashboard
npm install
npm install vue-router@4 pinia
npm install -D vitest @vue/test-utils jsdom
```

- [ ] **Step 2: Configure the dev proxy and Vitest**

Replace `Identitu.Dashboard/vite.config.ts` with:

```ts
import { defineConfig } from 'vite'
import vue from '@vitejs/plugin-vue'

export default defineConfig({
  plugins: [vue()],
  server: {
    port: 5173,
    proxy: {
      '/api': { target: 'http://localhost:5000', changeOrigin: true },
    },
  },
  test: {
    environment: 'jsdom',
    globals: true,
  },
})
```

Add to `Identitu.Dashboard/package.json` `"scripts"`: `"test": "vitest run"`.

- [ ] **Step 3: Add the router**

Create `Identitu.Dashboard/src/router/index.ts`:

```ts
import { createRouter, createWebHistory } from 'vue-router'
import LoginView from '../views/LoginView.vue'
import DashboardView from '../views/DashboardView.vue'

const router = createRouter({
  history: createWebHistory(),
  routes: [
    { path: '/login', name: 'login', component: LoginView },
    { path: '/', name: 'dashboard', component: DashboardView, meta: { requiresAuth: true } },
  ],
})

router.beforeEach((to) => {
  const token = localStorage.getItem('owner_token')
  if (to.meta.requiresAuth && !token) return { name: 'login' }
  if (to.name === 'login' && token) return { name: 'dashboard' }
})

export default router
```

- [ ] **Step 4: Wire up main.ts and App.vue**

Replace `Identitu.Dashboard/src/main.ts`:

```ts
import { createApp } from 'vue'
import { createPinia } from 'pinia'
import App from './App.vue'
import router from './router'

createApp(App).use(createPinia()).use(router).mount('#app')
```

Replace `Identitu.Dashboard/src/App.vue`:

```vue
<template>
  <RouterView />
</template>

<script setup lang="ts"></script>
```

- [ ] **Step 5: Create placeholder views so the build passes**

Create `Identitu.Dashboard/src/views/LoginView.vue`:

```vue
<template><div>Login</div></template>
<script setup lang="ts"></script>
```

Create `Identitu.Dashboard/src/views/DashboardView.vue`:

```vue
<template><div>Dashboard</div></template>
<script setup lang="ts"></script>
```

- [ ] **Step 6: Verify the build**

Run: `cd Identitu.Dashboard && npm run build`
Expected: build completes with no type errors.

- [ ] **Step 7: Commit**

```bash
cd /Users/giacomozoet/Developer/gistra
git add Identitu.Dashboard
git commit -m "feat: scaffold Vue 3 + Vite dashboard with router and pinia"
```

---

## Task 9: API client + auth store

**Files:**
- Create: `Identitu.Dashboard/src/api/client.ts`
- Create: `Identitu.Dashboard/src/stores/auth.ts`
- Test: `Identitu.Dashboard/src/stores/auth.test.ts`

**Interfaces:**
- Produces:
  - `api(path: string, init?: RequestInit): Promise<Response>` — attaches Bearer, redirects to `/login` on 401.
  - `useAuthStore()` with `token: Ref<string|null>`, `login(login, password): Promise<'ok'|'needs-password'|'invalid'>`, `setPassword(login, newPassword): Promise<boolean>`, `logout()`.
  - consumed by Tasks 10-11.

- [ ] **Step 1: Write the API client**

Create `Identitu.Dashboard/src/api/client.ts`:

```ts
export async function api(path: string, init: RequestInit = {}): Promise<Response> {
  const token = localStorage.getItem('owner_token')
  const headers = new Headers(init.headers)
  if (token) headers.set('Authorization', `Bearer ${token}`)
  if (init.body && !headers.has('Content-Type')) headers.set('Content-Type', 'application/json')

  const res = await fetch(path, { ...init, headers })
  if (res.status === 401) {
    localStorage.removeItem('owner_token')
    if (location.pathname !== '/login') location.assign('/login')
  }
  return res
}
```

- [ ] **Step 2: Write the failing auth-store test**

Create `Identitu.Dashboard/src/stores/auth.test.ts`:

```ts
import { setActivePinia, createPinia } from 'pinia'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { useAuthStore } from './auth'

describe('auth store', () => {
  beforeEach(() => {
    setActivePinia(createPinia())
    localStorage.clear()
    vi.restoreAllMocks()
  })

  it('stores token in localStorage on successful login', async () => {
    vi.stubGlobal('fetch', vi.fn(async () =>
      new Response(JSON.stringify({ token: 'abc' }), { status: 200 })))

    const store = useAuthStore()
    const result = await store.login('admin', 'pw')

    expect(result).toBe('ok')
    expect(store.token).toBe('abc')
    expect(localStorage.getItem('owner_token')).toBe('abc')
  })

  it('returns needs-password on 409', async () => {
    vi.stubGlobal('fetch', vi.fn(async () =>
      new Response(JSON.stringify({ error: 'PASSWORD_NOT_SET' }), { status: 409 })))

    const store = useAuthStore()
    expect(await store.login('admin', 'pw')).toBe('needs-password')
  })

  it('returns invalid on 401', async () => {
    vi.stubGlobal('fetch', vi.fn(async () =>
      new Response(JSON.stringify({ error: 'INVALID_CREDENTIALS' }), { status: 401 })))

    const store = useAuthStore()
    expect(await store.login('admin', 'pw')).toBe('invalid')
  })

  it('clears token on logout', () => {
    localStorage.setItem('owner_token', 'abc')
    const store = useAuthStore()
    store.logout()
    expect(store.token).toBeNull()
    expect(localStorage.getItem('owner_token')).toBeNull()
  })
})
```

- [ ] **Step 3: Run the test to verify it fails**

Run: `cd Identitu.Dashboard && npm test`
Expected: FAIL — `./auth` cannot be resolved.

- [ ] **Step 4: Implement the auth store**

Create `Identitu.Dashboard/src/stores/auth.ts`:

```ts
import { defineStore } from 'pinia'
import { ref } from 'vue'

export type LoginResult = 'ok' | 'needs-password' | 'invalid'

export const useAuthStore = defineStore('auth', () => {
  const token = ref<string | null>(localStorage.getItem('owner_token'))

  async function login(login: string, password: string): Promise<LoginResult> {
    const res = await fetch('/api/auth/owner/login', {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ login, password }),
    })
    if (res.status === 409) return 'needs-password'
    if (!res.ok) return 'invalid'
    const data = await res.json()
    token.value = data.token
    localStorage.setItem('owner_token', data.token)
    return 'ok'
  }

  async function setPassword(login: string, newPassword: string): Promise<boolean> {
    const res = await fetch('/api/auth/owner/set-password', {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ login, newPassword }),
    })
    return res.status === 204
  }

  function logout() {
    token.value = null
    localStorage.removeItem('owner_token')
  }

  return { token, login, setPassword, logout }
})
```

- [ ] **Step 5: Run the test to verify it passes**

Run: `cd Identitu.Dashboard && npm test`
Expected: PASS (4 auth store tests).

- [ ] **Step 6: Commit**

```bash
cd /Users/giacomozoet/Developer/gistra
git add Identitu.Dashboard/src/api/client.ts \
        Identitu.Dashboard/src/stores/auth.ts \
        Identitu.Dashboard/src/stores/auth.test.ts
git commit -m "feat: add dashboard api client and auth store"
```

---

## Task 10: Login view (with first-login set-password)

**Files:**
- Modify: `Identitu.Dashboard/src/views/LoginView.vue`

**Interfaces:**
- Consumes: `useAuthStore()` (Task 9).
- Produces: a working login screen that routes to `/` on success and offers a set-password path on `needs-password`.

- [ ] **Step 1: Implement the login view**

Replace `Identitu.Dashboard/src/views/LoginView.vue`:

```vue
<template>
  <div class="login">
    <h1>Owner Dashboard</h1>
    <form @submit.prevent="submit">
      <label>Login <input v-model="login" autocomplete="username" /></label>
      <label>Password
        <input v-model="password" type="password" autocomplete="current-password" />
      </label>
      <p v-if="needsPassword" class="hint">
        First login — choose a password. Submitting will set it, then log you in.
      </p>
      <p v-if="error" class="error">{{ error }}</p>
      <button type="submit" :disabled="busy">{{ needsPassword ? 'Set password & sign in' : 'Sign in' }}</button>
    </form>
  </div>
</template>

<script setup lang="ts">
import { ref } from 'vue'
import { useRouter } from 'vue-router'
import { useAuthStore } from '../stores/auth'

const auth = useAuthStore()
const router = useRouter()
const login = ref('')
const password = ref('')
const needsPassword = ref(false)
const error = ref('')
const busy = ref(false)

async function submit() {
  busy.value = true
  error.value = ''
  try {
    if (needsPassword.value) {
      const ok = await auth.setPassword(login.value, password.value)
      if (!ok) { error.value = 'Could not set password.'; return }
    }
    const result = await auth.login(login.value, password.value)
    if (result === 'ok') { router.push({ name: 'dashboard' }); return }
    if (result === 'needs-password') { needsPassword.value = true; return }
    error.value = 'Invalid login or password.'
  } finally {
    busy.value = false
  }
}
</script>

<style scoped>
.login { max-width: 320px; margin: 4rem auto; display: grid; gap: 1rem; }
form { display: grid; gap: 0.75rem; }
label { display: grid; gap: 0.25rem; }
.error { color: #b00020; }
.hint { color: #555; font-size: 0.9rem; }
</style>
```

- [ ] **Step 2: Verify the build**

Run: `cd Identitu.Dashboard && npm run build`
Expected: build completes with no type errors.

- [ ] **Step 3: Commit**

```bash
cd /Users/giacomozoet/Developer/gistra
git add Identitu.Dashboard/src/views/LoginView.vue
git commit -m "feat: add owner login view with first-login set-password"
```

---

## Task 11: Dashboard view — date range, entries table, visitors table

**Files:**
- Create: `Identitu.Dashboard/src/components/DateRangePicker.vue`, `EntriesTable.vue`, `VisitorsTable.vue`
- Modify: `Identitu.Dashboard/src/views/DashboardView.vue`
- Test: `Identitu.Dashboard/src/components/EntriesTable.test.ts`

**Interfaces:**
- Consumes: `api()` (Task 9).
- Produces: the working MVP dashboard.

- [ ] **Step 1: Write the failing component test**

Create `Identitu.Dashboard/src/components/EntriesTable.test.ts`:

```ts
import { mount } from '@vue/test-utils'
import { describe, expect, it } from 'vitest'
import EntriesTable from './EntriesTable.vue'

describe('EntriesTable', () => {
  it('renders one row per entry', () => {
    const wrapper = mount(EntriesTable, {
      props: {
        items: [
          { id: 1, fecha: '2026-01-01T10:00:00', code: 'a', name: 'Ana', surname: 'Ruiz', sala: 'Sala1', tipoDocumento: 'DNI', tipo: 'in' },
          { id: 2, fecha: '2026-01-02T11:00:00', code: 'b', name: 'Bob', surname: 'Diaz', sala: 'Sala2', tipoDocumento: 'DNI', tipo: 'in' },
        ],
      },
    })
    expect(wrapper.findAll('tbody tr')).toHaveLength(2)
    expect(wrapper.text()).toContain('Ana')
  })
})
```

- [ ] **Step 2: Run the test to verify it fails**

Run: `cd Identitu.Dashboard && npm test`
Expected: FAIL — `./EntriesTable.vue` cannot be resolved.

- [ ] **Step 3: Implement the tables**

Create `Identitu.Dashboard/src/components/EntriesTable.vue`:

```vue
<template>
  <table>
    <thead>
      <tr><th>When</th><th>Code</th><th>Name</th><th>Sala</th><th>Type</th></tr>
    </thead>
    <tbody>
      <tr v-for="e in items" :key="e.id">
        <td>{{ new Date(e.fecha).toLocaleString() }}</td>
        <td>{{ e.code }}</td>
        <td>{{ e.name }} {{ e.surname }}</td>
        <td>{{ e.sala }}</td>
        <td>{{ e.tipo }}</td>
      </tr>
    </tbody>
  </table>
</template>

<script setup lang="ts">
export interface Entry {
  id: number; fecha: string; code: string; name: string;
  surname: string; sala: string; tipoDocumento: string; tipo: string;
}
defineProps<{ items: Entry[] }>()
</script>
```

Create `Identitu.Dashboard/src/components/VisitorsTable.vue`:

```vue
<template>
  <table>
    <thead>
      <tr><th>Code</th><th>Name</th><th>Entries</th><th>First</th><th>Last</th></tr>
    </thead>
    <tbody>
      <tr v-for="v in items" :key="v.code">
        <td>{{ v.code }}</td>
        <td>{{ v.name }} {{ v.surname }}</td>
        <td>{{ v.entryCount }}</td>
        <td>{{ new Date(v.firstSeen).toLocaleString() }}</td>
        <td>{{ new Date(v.lastSeen).toLocaleString() }}</td>
      </tr>
    </tbody>
  </table>
</template>

<script setup lang="ts">
export interface Visitor {
  code: string; name: string; surname: string;
  entryCount: number; firstSeen: string; lastSeen: string;
}
defineProps<{ items: Visitor[] }>()
</script>
```

Create `Identitu.Dashboard/src/components/DateRangePicker.vue`:

```vue
<template>
  <div class="range">
    <label>From <input type="date" :value="from" @input="emitFrom" /></label>
    <label>To <input type="date" :value="to" @input="emitTo" /></label>
  </div>
</template>

<script setup lang="ts">
defineProps<{ from: string; to: string }>()
const emit = defineEmits<{ 'update:from': [string]; 'update:to': [string] }>()
const emitFrom = (e: Event) => emit('update:from', (e.target as HTMLInputElement).value)
const emitTo = (e: Event) => emit('update:to', (e.target as HTMLInputElement).value)
</script>

<style scoped>
.range { display: flex; gap: 1rem; }
label { display: grid; gap: 0.25rem; }
</style>
```

- [ ] **Step 4: Run the test to verify it passes**

Run: `cd Identitu.Dashboard && npm test`
Expected: PASS (EntriesTable test + auth store tests).

- [ ] **Step 5: Implement the dashboard view**

Replace `Identitu.Dashboard/src/views/DashboardView.vue`:

```vue
<template>
  <div class="dashboard">
    <header>
      <h1>Salas — Activity</h1>
      <button @click="signOut">Sign out</button>
    </header>

    <section class="controls">
      <DateRangePicker v-model:from="from" v-model:to="to" />
      <label>Sala
        <select v-model="sala">
          <option value="">All</option>
          <option v-for="s in salas" :key="s" :value="s">{{ s }}</option>
        </select>
      </label>
      <button @click="load" :disabled="busy">Apply</button>
    </section>

    <p v-if="error" class="error">{{ error }}</p>

    <section>
      <h2>Visitors ({{ visitors.length }})</h2>
      <VisitorsTable :items="visitors" />
    </section>

    <section>
      <h2>Entries ({{ total }})</h2>
      <EntriesTable :items="entries" />
      <div class="pager">
        <button @click="prev" :disabled="page <= 1">Prev</button>
        <span>Page {{ page }}</span>
        <button @click="next" :disabled="page * pageSize >= total">Next</button>
      </div>
    </section>
  </div>
</template>

<script setup lang="ts">
import { onMounted, ref } from 'vue'
import { useRouter } from 'vue-router'
import { api } from '../api/client'
import { useAuthStore } from '../stores/auth'
import DateRangePicker from '../components/DateRangePicker.vue'
import EntriesTable, { type Entry } from '../components/EntriesTable.vue'
import VisitorsTable, { type Visitor } from '../components/VisitorsTable.vue'

const auth = useAuthStore()
const router = useRouter()

const today = new Date().toISOString().slice(0, 10)
const monthAgo = new Date(Date.now() - 30 * 864e5).toISOString().slice(0, 10)
const from = ref(monthAgo)
const to = ref(today)
const sala = ref('')
const page = ref(1)
const pageSize = 50

const salas = ref<string[]>([])
const entries = ref<Entry[]>([])
const visitors = ref<Visitor[]>([])
const total = ref(0)
const busy = ref(false)
const error = ref('')

function rangeParams() {
  const p = new URLSearchParams({ from: `${from.value}T00:00:00`, to: `${to.value}T23:59:59` })
  if (sala.value) p.set('sala', sala.value)
  return p
}

async function load() {
  busy.value = true
  error.value = ''
  try {
    const ep = rangeParams()
    ep.set('page', String(page.value))
    ep.set('pageSize', String(pageSize))
    const [eRes, vRes] = await Promise.all([
      api(`/api/stats/entries?${ep}`),
      api(`/api/stats/visitors?${rangeParams()}`),
    ])
    if (!eRes.ok || !vRes.ok) { error.value = 'Failed to load stats.'; return }
    const ePage = await eRes.json()
    entries.value = ePage.items
    total.value = ePage.total
    visitors.value = await vRes.json()
  } finally {
    busy.value = false
  }
}

async function loadSalas() {
  const res = await api('/api/stats/salas')
  if (res.ok) salas.value = await res.json()
}

function next() { page.value++; load() }
function prev() { if (page.value > 1) { page.value--; load() } }
function signOut() { auth.logout(); router.push({ name: 'login' }) }

onMounted(() => { loadSalas(); load() })
</script>

<style scoped>
.dashboard { max-width: 960px; margin: 2rem auto; display: grid; gap: 1.5rem; }
header { display: flex; justify-content: space-between; align-items: center; }
.controls { display: flex; gap: 1rem; align-items: end; flex-wrap: wrap; }
table { width: 100%; border-collapse: collapse; }
th, td { border-bottom: 1px solid #ddd; padding: 0.4rem 0.6rem; text-align: left; }
.pager { display: flex; gap: 0.75rem; align-items: center; margin-top: 0.5rem; }
.error { color: #b00020; }
</style>
```

- [ ] **Step 6: Verify build and tests**

Run: `cd Identitu.Dashboard && npm run build && npm test`
Expected: build passes; all tests green.

- [ ] **Step 7: Manual smoke check (optional)**

Start the backend (`dotnet run --project Identitu.Central`) and the dashboard
(`cd Identitu.Dashboard && npm run dev`), open `http://localhost:5173`, log in as
the seeded owner, pick a range, and confirm entries + visitors render.

- [ ] **Step 8: Commit**

```bash
cd /Users/giacomozoet/Developer/gistra
git add Identitu.Dashboard/src
git commit -m "feat: add dashboard view with date range, entries and visitors tables"
```

---

## Self-Review notes (already applied)

- **Spec coverage:** owner auth (Tasks 2-4), entries list (Tasks 5-6), visitors list (Tasks 5-6), salas filter (Tasks 5-6, 11), Vue SPA in `/Identitu.Dashboard` (Tasks 8-11), docs update incl. bilingual + Postman (Task 7), tests backend + frontend (Tasks 3, 5, 9, 11). Green-baseline blocker handled (Task 1).
- **Salas source:** `GET /api/stats/salas` returns distinct `evento` values from `controlstatics` (dependency-free; reflects salas that actually have data) rather than config keys — a deliberate refinement of the spec wording.
- **Out of scope (unchanged):** per-owner scoping, charts/demographics, denied-entry capture, full admin password reset.
