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
