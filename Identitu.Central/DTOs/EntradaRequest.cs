namespace Identitu.Central.DTOs;

public class EntradaRequest
{
    public string NumeroDocumento { get; set; } = "";
    public DateTime UltimaSincronizacionLocal { get; set; }
}
