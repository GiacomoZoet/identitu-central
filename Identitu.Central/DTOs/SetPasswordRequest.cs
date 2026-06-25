using System.ComponentModel.DataAnnotations;

namespace Identitu.Central.DTOs;

public class SetPasswordRequest
{
    [Required]
    public string Login { get; set; } = "";
    [Required]
    [MinLength(8)]
    public string NewPassword { get; set; } = "";
}
