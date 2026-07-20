using System.ComponentModel.DataAnnotations.Schema;

namespace Identitu.Central.Models;

[Table("clients")]
public class Client
{
    public static readonly DateTime NotDeletedSentinel = new DateTime(9999, 12, 31, 23, 59, 59);

    [Column("id")]
    public long Id { get; set; }

    [Column("code")]
    public string Code { get; set; } = "";

    [Column("document_type")]
    public string DocumentType { get; set; } = "";

    [Column("name")]
    public string Name { get; set; } = "";

    [Column("last_name")]
    public string LastName { get; set; } = "";

    [Column("date_of_birth")]
    public DateOnly DateOfBirth { get; set; }

    [Column("sex")]
    public string Sex { get; set; } = "";

    [Column("nationality")]
    public string Nationality { get; set; } = "";

    [Column("comments")]
    public string Comments { get; set; } = "";

    [Column("email")]
    public string Email { get; set; } = "";

    [Column("phone")]
    public string Phone { get; set; } = "";

    [Column("code_2")]
    public string Code2 { get; set; } = "";

    [Column("document_2_type")]
    public string Document2Type { get; set; } = "";

    [Column("created_by")]
    public string CreatedBy { get; set; } = "";

    [Column("created")]
    public DateTime Created { get; set; } = DateTime.Now;

    [Column("modified")]
    public DateTime Modified { get; set; } = DateTime.Now;

    [Column("deleted")]
    public DateTime Deleted { get; set; } = new DateTime(9999, 12, 31, 23, 59, 59);
}
