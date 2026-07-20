using System.ComponentModel.DataAnnotations.Schema;

namespace Identitu.Central.Models;

[Table("salacredentials")]
public class SalaCredential
{
    [Column("sala_id")]
    public string SalaId { get; set; } = "";

    [Column("api_key_hash")]
    public string ApiKeyHash { get; set; } = "";

    [Column("activo")]
    public bool Activo { get; set; } = true;
}
