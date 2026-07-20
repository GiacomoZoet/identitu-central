namespace Identitu.Central.DTOs;

public class AccessResponse
{
    public bool Acceso { get; set; }
    public ClientDto? Client { get; set; }
    public List<ClientDto> Changes { get; set; } = new();
}
