using System.ComponentModel.DataAnnotations.Schema;

namespace Identitu.Central.Models;

[Table("users")]
public class SystemUser
{
    [Column("id")]
    public long Id { get; set; }

    [Column("login")]
    public string Login { get; set; } = "";

    [Column("password")]
    public string Password { get; set; } = "";

    [Column("rol")]
    public int Rol { get; set; } = 1;

    [Column("isRememberUser")]
    public int IsRememberUser { get; set; } = 0;

    [Column("email")]
    public string Email { get; set; } = "";

    [Column("isTempPass")]
    public int IsTempPass { get; set; } = 0;

    [Column("created_at")]
    public DateTime CreatedAt { get; set; } = DateTime.Now;

    [Column("updated_at")]
    public DateTime UpdatedAt { get; set; } = DateTime.Now;

    [Column("nombre")]
    public string Nombre { get; set; } = "";

    [Column("code")]
    public string Code { get; set; } = "";

    [Column("password_hash")]
    public string? PasswordHash { get; set; }
}
