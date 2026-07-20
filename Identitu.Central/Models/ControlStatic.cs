using System.ComponentModel.DataAnnotations.Schema;

namespace Identitu.Central.Models;

[Table("controlstatics")]
public class ControlStatic
{
    [Column("id")]
    public long Id { get; set; }

    [Column("fecha")]
    public DateTime Fecha { get; set; } = DateTime.Now;

    [Column("code")]
    public string Code { get; set; } = "";

    [Column("tipo_documento")]
    public string TipoDocumento { get; set; } = "";

    // The access outcome, e.g. "ACCESO PERMITIDO - usuario NO registrado".
    [Column("evento")]
    public string Evento { get; set; } = "";

    // The venue the entry was recorded at. Matches salacredentials.sala_id.
    // Blank on rows predating multi-sala support.
    [Column("sala")]
    public string Sala { get; set; } = "";

    [Column("fecha_nacimiento")]
    public DateOnly FechaNacimiento { get; set; }

    [Column("tipo")]
    public string Tipo { get; set; } = "";

    [Column("name")]
    public string Name { get; set; } = "";

    [Column("surname")]
    public string Surname { get; set; } = "";

    [Column("modo")]
    public string Modo { get; set; } = "";

    [Column("mrz_string")]
    public string MrzString { get; set; } = "";

    [Column("mrz_tipo")]
    public string MrzTipo { get; set; } = "";
}
