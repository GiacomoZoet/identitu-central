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
