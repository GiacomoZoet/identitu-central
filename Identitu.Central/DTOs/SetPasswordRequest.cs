namespace Identitu.Central.DTOs;

public class SetPasswordRequest
{
    public string Login { get; set; } = "";
    public string NewPassword { get; set; } = "";
}
