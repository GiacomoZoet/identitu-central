namespace Identitu.Central.DTOs;

public class EntryDto
{
    public long Id { get; set; }
    public DateTime Fecha { get; set; }
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public string Surname { get; set; } = "";
    public string Sala { get; set; } = "";
    public string TipoDocumento { get; set; } = "";
    public string Tipo { get; set; } = "";
}
