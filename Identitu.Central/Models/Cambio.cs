namespace Identitu.Central.Models;

public class Cambio
{
    public int Id { get; set; }
    public string TipoCambio { get; set; } = "";   // INSERTAR | ACTUALIZAR | ELIMINAR | SUSPENDER
    public string NumeroDocumento { get; set; } = "";
    public int? PersonaId { get; set; }
    public DateTime FechaCambio { get; set; } = DateTime.UtcNow;
    public string CambiadoPor { get; set; } = "";  // SalaId from JWT
    public string? Detalle { get; set; }
}
