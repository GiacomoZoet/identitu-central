using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Identitu.Central.Data;
using Identitu.Central.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace Identitu.Central.Services;

public class OwnerAuthService
{
    private readonly AppDbContext _db;
    private readonly JwtConfig _jwt;
    private readonly int _ownerRol;

    public OwnerAuthService(AppDbContext db, IOptions<JwtConfig> jwt, IConfiguration config)
    {
        _db = db;
        _jwt = jwt.Value;
        _ownerRol = config.GetValue<int?>("Owner:Rol") ?? 1;
    }

    public async Task<OwnerLoginResult> LoginAsync(string login, string password)
    {
        var user = await _db.SystemUsers
            .FirstOrDefaultAsync(u => u.Login == login && u.Rol == _ownerRol);

        if (user == null)
            return OwnerLoginResult.InvalidCredentials;
        // The legacy `password` values are an unverifiable non-bcrypt scheme; treat the
        // account as having no usable password until an owner sets a bcrypt one.
        if (!IsBcryptHash(user.Password))
            return OwnerLoginResult.PasswordNotSet;
        if (!BCrypt.Net.BCrypt.Verify(password, user.Password))
            return OwnerLoginResult.InvalidCredentials;

        return OwnerLoginResult.Success(GenerateToken(user));
    }

    public async Task<bool> SetPasswordAsync(string login, string newPassword)
    {
        var user = await _db.SystemUsers
            .FirstOrDefaultAsync(u => u.Login == login && u.Rol == _ownerRol);

        // Bootstrap only: allowed while the stored value is still the legacy (non-bcrypt)
        // value. Once a bcrypt password exists we refuse to overwrite it here.
        if (user == null || IsBcryptHash(user.Password))
            return false;

        user.Password = BCrypt.Net.BCrypt.HashPassword(newPassword);
        await _db.SaveChangesAsync();
        return true;
    }

    private static bool IsBcryptHash(string? value) =>
        !string.IsNullOrEmpty(value) &&
        (value.StartsWith("$2a$") || value.StartsWith("$2b$") || value.StartsWith("$2y$"));

    private string GenerateToken(SystemUser user)
    {
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_jwt.Secret));
        var signingCredentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

        var claims = new[]
        {
            new Claim(JwtRegisteredClaimNames.Sub, user.Login),
            new Claim("role", "owner"),
            new Claim("name", user.Nombre)
        };

        var token = new JwtSecurityToken(
            issuer: _jwt.Issuer,
            audience: _jwt.Audience,
            claims: claims,
            expires: DateTime.UtcNow.AddHours(8),
            signingCredentials: signingCredentials);

        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}
