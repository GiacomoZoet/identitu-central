namespace Identitu.Central.DTOs;

public class HuellaRequest
{
    // Base64-encoded fingerprint template from the scanner
    public string Template { get; set; } = "";
    public DateTime? Desde { get; set; }
}
