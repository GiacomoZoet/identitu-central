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
