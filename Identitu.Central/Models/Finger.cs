using System.ComponentModel.DataAnnotations.Schema;

namespace Identitu.Central.Models;

[Table("fingers")]
public class Finger
{
    [Column("id")]
    public int Id { get; set; }

    [Column("id_code")]
    public string IdCode { get; set; } = "";

    [Column("feature")]
    public byte[]? Feature { get; set; }

    [Column("image")]
    public byte[]? Image { get; set; }

    [Column("modified_at")]
    public DateTime ModifiedAt { get; set; }

    [Column("num")]
    public int Num { get; set; } = 1;
}
