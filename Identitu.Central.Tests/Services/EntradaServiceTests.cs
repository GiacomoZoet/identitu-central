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
