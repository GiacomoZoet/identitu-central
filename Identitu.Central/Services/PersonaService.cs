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
        await _db.SaveChangesAsync(); // gets persona.Id from DB

        _db.Cambios.Add(new Cambio
        {
            TipoCambio = "INSERTAR",
            NumeroDocumento = req.NumeroDocumento,
            PersonaId = persona.Id,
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
        if (req.HuellaHash != null)
        {
            // Check new hash doesn't already belong to a different persona
            if (await _db.Personas.AnyAsync(p => p.HuellaHash == req.HuellaHash && p.NumeroDocumento != documento))
                throw new ServiceException("DUPLICATE_HUELLA",
                    "A persona with this fingerprint hash already exists.");
            persona.HuellaHash = req.HuellaHash;
        }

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
