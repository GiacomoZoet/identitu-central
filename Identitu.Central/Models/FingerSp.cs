using System.ComponentModel.DataAnnotations.Schema;

namespace Identitu.Central.Models;

[Table("fingers_sp")]
public class FingerSp
{
    [Column("id")]
    public int Id { get; set; }

    [Column("id_code")]
    public string IdCode { get; set; } = "";

    [Column("template")]
    public byte[]? Template { get; set; }

    [Column("image")]
    public byte[]? Image { get; set; }

    [Column("templateSize")]
    public int TemplateSize { get; set; }

    [Column("enrollQuality")]
    public int EnrollQuality { get; set; }

    [Column("templateType")]
    public string TemplateType { get; set; } = "";

    [Column("modified_at")]
    public DateTime ModifiedAt { get; set; }

    [Column("num")]
    public int Num { get; set; } = 1;
}
