using Identitu.Central.Models;

namespace Identitu.Central.DTOs;

public class EntradaResponse
{
    public bool Acceso { get; set; }
    public PersonaDto? Persona { get; set; }
    public List<Cambio> CambiosPendientes { get; set; } = new();
    public int TotalCambios { get; set; }
}
