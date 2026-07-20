using Identitu.Central.Data;
using Identitu.Central.DTOs;
using Identitu.Central.Models;
using Microsoft.EntityFrameworkCore;

namespace Identitu.Central.Services;

public class AccessService
{
    private readonly AppDbContext _db;

    public AccessService(AppDbContext db)
    {
        _db = db;
    }

    public async Task<AccessResponse> ProcessAccessAsync(AccessRequest req, string salaId)
    {
        var client = await _db.Clients
            .FirstOrDefaultAsync(c => c.Code == req.Code && c.Deleted == Client.NotDeletedSentinel);

        bool acceso = client != null;

        if (client != null)
        {
            _db.ControlStatics.Add(new ControlStatic
            {
                Fecha = DateTime.Now,
                Code = client.Code,
                TipoDocumento = req.TipoDocumento,
                // Sala comes from the JWT claim, never the request body: a terminal
                // must not be able to log entries as though it were another venue.
                Sala = salaId,
                Evento = req.Evento,
                FechaNacimiento = client.DateOfBirth,
                Tipo = req.Tipo,
                Name = client.Name,
                Surname = client.LastName,
                Modo = req.Modo,
                MrzString = req.MrzString,
                MrzTipo = req.MrzTipo
            });
            await _db.SaveChangesAsync();
        }

        // Piggyback: return everything that changed since the sala's last sync
        var changes = await _db.Clients
            .Where(c => c.Modified > req.LastSync)
            .ToListAsync();

        return new AccessResponse
        {
            Acceso = acceso,
            Client = client == null ? null : ClientDto.From(client),
            Changes = changes.Select(ClientDto.From).ToList()
        };
    }
}
