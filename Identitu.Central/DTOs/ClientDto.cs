using Identitu.Central.Models;

namespace Identitu.Central.DTOs;

public class ClientDto
{
    public long Id { get; set; }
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
    public string CreatedBy { get; set; } = "";
    public DateTime Created { get; set; }
    public DateTime Modified { get; set; }
    public DateTime Deleted { get; set; }

    public static ClientDto From(Client c) => new()
    {
        Id = c.Id,
        Code = c.Code,
        DocumentType = c.DocumentType,
        Name = c.Name,
        LastName = c.LastName,
        DateOfBirth = c.DateOfBirth,
        Sex = c.Sex,
        Nationality = c.Nationality,
        Comments = c.Comments,
        Email = c.Email,
        Phone = c.Phone,
        Code2 = c.Code2,
        Document2Type = c.Document2Type,
        CreatedBy = c.CreatedBy,
        Created = c.Created,
        Modified = c.Modified,
        Deleted = c.Deleted
    };
}
