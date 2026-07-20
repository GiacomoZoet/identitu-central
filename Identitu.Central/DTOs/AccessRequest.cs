namespace Identitu.Central.DTOs;

public class AccessRequest
{
    public string Code { get; set; } = "";
    public string TipoDocumento { get; set; } = "";
    public string Evento { get; set; } = "";
    public string Tipo { get; set; } = "";
    public string Modo { get; set; } = "";
    public string MrzString { get; set; } = "";
    public string MrzTipo { get; set; } = "";
    public DateTime LastSync { get; set; }
}
