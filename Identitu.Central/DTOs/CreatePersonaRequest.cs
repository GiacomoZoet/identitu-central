namespace Identitu.Central.DTOs;

public class CreatePersonaRequest
{
    public string NumeroDocumento { get; set; } = "";
    public string Nombre { get; set; } = "";
    public string HuellaHash { get; set; } = "";
}
