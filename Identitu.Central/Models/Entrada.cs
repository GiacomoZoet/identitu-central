namespace Identitu.Central.Models;

public class Entrada
{
    public int Id { get; set; }
    public string NumeroDocumento { get; set; } = "";
    public string SalaId { get; set; } = "";
    public DateTime FechaEntrada { get; set; } = DateTime.UtcNow;
    public bool Acceso { get; set; }
}
