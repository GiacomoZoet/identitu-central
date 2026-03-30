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

    [Fact]
    public async Task UpdateAsync_DuplicateHuella_ThrowsServiceException()
    {
        using var ctx = CreateContext();
        ctx.Personas.Add(new Persona
        {
            NumeroDocumento = "UPD01",
            Nombre = "Person A",
            HuellaHash = "existingHash",
            Activo = true,
            FechaRegistro = DateTime.UtcNow,
            SalaOrigen = "Sala1"
        });
        ctx.Personas.Add(new Persona
        {
            NumeroDocumento = "UPD02",
            Nombre = "Person B",
            HuellaHash = "otherHash",
            Activo = true,
            FechaRegistro = DateTime.UtcNow,
            SalaOrigen = "Sala1"
        });
        await ctx.SaveChangesAsync();

        var service = new PersonaService(ctx);
        var ex = await Assert.ThrowsAsync<ServiceException>(
            () => service.UpdateAsync("UPD02", new UpdatePersonaRequest { HuellaHash = "existingHash" }, "Sala1"));

        Assert.Equal("DUPLICATE_HUELLA", ex.ErrorCode);
    }

    // ── GetByHuella ─────────────────────────────────────────────────────────

    [Fact]
    public async Task GetByHuella_ActivePersona_ReturnsDto()
    {
        using var ctx = CreateContext();
        ctx.Personas.Add(new Persona
        {
            NumeroDocumento = "HUELLA01",
            Nombre = "Hugo",
            HuellaHash = "uniqueHash99",
            Activo = true,
            FechaRegistro = DateTime.UtcNow,
            SalaOrigen = "Sala1"
        });
        await ctx.SaveChangesAsync();

        var service = new PersonaService(ctx);
        var dto = await service.GetByHuellaAsync("uniqueHash99");

        Assert.NotNull(dto);
        Assert.Equal("Hugo", dto!.Nombre);
    }

    [Fact]
    public async Task GetByHuella_InactivePersona_ReturnsNull()
    {
        using var ctx = CreateContext();
        ctx.Personas.Add(new Persona
        {
            NumeroDocumento = "HUELLA02",
            Nombre = "Ines",
            HuellaHash = "inactiveHash",
            Activo = false,
            FechaRegistro = DateTime.UtcNow,
            SalaOrigen = "Sala1"
        });
        await ctx.SaveChangesAsync();

        var service = new PersonaService(ctx);
        var dto = await service.GetByHuellaAsync("inactiveHash");

        Assert.Null(dto);
    }

    // ── GetSyncAsync ─────────────────────────────────────────────────────────

    [Fact]
    public async Task GetSyncAsync_ReturnsOnlyPersonasWithCambiosNewerThanDate()
    {
        using var ctx = CreateContext();
        var syncDate = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);

        ctx.Personas.Add(new Persona
        {
            NumeroDocumento = "SYNC01",
            Nombre = "New",
            HuellaHash = "hS1",
            Activo = true,
            FechaRegistro = DateTime.UtcNow,
            SalaOrigen = "Sala1"
        });
        ctx.Personas.Add(new Persona
        {
            NumeroDocumento = "SYNC02",
            Nombre = "Old",
            HuellaHash = "hS2",
            Activo = true,
            FechaRegistro = DateTime.UtcNow,
            SalaOrigen = "Sala1"
        });
        ctx.Cambios.Add(new Cambio
        {
            TipoCambio = "INSERTAR",
            NumeroDocumento = "SYNC01",
            FechaCambio = new DateTime(2026, 1, 15, 0, 0, 0, DateTimeKind.Utc), // AFTER syncDate
            CambiadoPor = "Sala1"
        });
        ctx.Cambios.Add(new Cambio
        {
            TipoCambio = "INSERTAR",
            NumeroDocumento = "SYNC02",
            FechaCambio = new DateTime(2025, 12, 31, 0, 0, 0, DateTimeKind.Utc), // BEFORE syncDate
            CambiadoPor = "Sala1"
        });
        await ctx.SaveChangesAsync();

        var service = new PersonaService(ctx);
        var result = await service.GetSyncAsync(syncDate);

        Assert.Single(result);
        Assert.Equal("SYNC01", result[0].NumeroDocumento);
    }

    [Fact]
    public async Task GetSyncAsync_IncludesInactivePersonasWithRecentCambios()
    {
        using var ctx = CreateContext();
        var syncDate = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);

        ctx.Personas.Add(new Persona
        {
            NumeroDocumento = "SYNC03",
            Nombre = "Deleted",
            HuellaHash = "hS3",
            Activo = false, // inactive (soft-deleted)
            FechaRegistro = DateTime.UtcNow,
            SalaOrigen = "Sala1"
        });
        ctx.Cambios.Add(new Cambio
        {
            TipoCambio = "ELIMINAR",
            NumeroDocumento = "SYNC03",
            FechaCambio = new DateTime(2026, 1, 10, 0, 0, 0, DateTimeKind.Utc), // AFTER syncDate
            CambiadoPor = "Sala1"
        });
        await ctx.SaveChangesAsync();

        var service = new PersonaService(ctx);
        var result = await service.GetSyncAsync(syncDate);

        Assert.Single(result);
        Assert.Equal("SYNC03", result[0].NumeroDocumento);
        Assert.False(result[0].Activo); // inactive persona included in sync
    }
}
