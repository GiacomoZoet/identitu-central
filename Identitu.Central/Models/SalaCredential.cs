namespace Identitu.Central.Models;

public class SalaCredential
{
    public string SalaId { get; set; } = "";
    public string ApiKeyHash { get; set; } = "";
    public bool Activo { get; set; } = true;
}
