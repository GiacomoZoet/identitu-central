// Identitu.Central/Services/AuthService.cs
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Identitu.Central.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace Identitu.Central.Services;

public class AuthService
{
    private readonly AppDbContext _db;
    private readonly JwtConfig _jwt;

    public AuthService(AppDbContext db, IOptions<JwtConfig> jwtOptions)
    {
        _db = db;
        _jwt = jwtOptions.Value;
    }

    /// <summary>
    /// Validates a raw API key against the stored BCrypt hash for the given salaId.
    /// Returns a signed JWT on success, null on failure.
    /// </summary>
    public async Task<string?> ValidateAndGenerateTokenAsync(string apiKey, string salaId)
    {
        var credential = await _db.SalaCredentials
            .FirstOrDefaultAsync(s => s.SalaId == salaId && s.Activo);

        if (credential == null || !BCrypt.Net.BCrypt.Verify(apiKey, credential.ApiKeyHash))
            return null;

        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_jwt.Secret));
        var signingCredentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

        var claims = new[]
        {
            new Claim(JwtRegisteredClaimNames.Sub, salaId),
            new Claim("sala", salaId)  // extracted by controllers: User.FindFirst("sala")
        };

        var token = new JwtSecurityToken(
            issuer: _jwt.Issuer,
            audience: _jwt.Audience,
            claims: claims,
            expires: DateTime.UtcNow.AddHours(8),
            signingCredentials: signingCredentials
        );

        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}
