namespace Identitu.Central.DTOs;

public class CreateClientRequest
{
    public string Code { get; set; } = "";
    public string DocumentType { get; set; } = "";
    public string Name { get; set; } = "";
    public string LastName { get; set; } = "";
    public DateOnly DateOfBirth { get; set; }
    public string Sex { get; set; } = "";
    public string Nationality { get; set; } = "";
    public string Comments { get; set; } = "";
    public string Email { get; set; } = "";
    public string Phone { get; set; } = "";
    public string Code2 { get; set; } = "";
    public string Document2Type { get; set; } = "";
}
