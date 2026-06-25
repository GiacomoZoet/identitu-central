using System.ComponentModel.DataAnnotations;

namespace Identitu.Central.DTOs;

public class OwnerLoginRequest
{
    [Required]
    public string Login { get; set; } = "";
    [Required]
    public string Password { get; set; } = "";
}
