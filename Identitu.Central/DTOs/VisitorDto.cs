namespace Identitu.Central.DTOs;

public class VisitorDto
{
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public string Surname { get; set; } = "";
    public int EntryCount { get; set; }
    public DateTime FirstSeen { get; set; }
    public DateTime LastSeen { get; set; }
}
