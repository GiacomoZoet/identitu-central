namespace Identitu.Central.DTOs;

public class VisitorProfileDto
{
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public string Surname { get; set; } = "";
    public string DocumentType { get; set; } = "";
    public DateOnly? DateOfBirth { get; set; }
    public string Email { get; set; } = "";
    public string Phone { get; set; } = "";
    public int TotalEntries { get; set; }
    public DateTime FirstSeen { get; set; }
    public DateTime LastSeen { get; set; }
    public List<SalaCountDto> BySala { get; set; } = new();
}
