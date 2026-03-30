using Identitu.Central.DTOs;
using Identitu.Central.Services;
using Microsoft.AspNetCore.Mvc;

namespace Identitu.Central.Controllers;

[ApiController]
[Route("api/[controller]")]
public class AuthController : ControllerBase
{
    private readonly AuthService _auth;

    public AuthController(AuthService auth)
    {
        _auth = auth;
    }

    // POST /api/auth/token
    // Postman body: { "apiKey": "your-raw-key", "salaId": "Sala1" }
    [HttpPost("token")]
    public async Task<IActionResult> Token([FromBody] TokenRequest req)
    {
        var token = await _auth.ValidateAndGenerateTokenAsync(req.ApiKey, req.SalaId);

        if (token == null)
            return Unauthorized(new ErrorResponse
            {
                Error = "INVALID_CREDENTIALS",
                Message = "Invalid API key or sala ID."
            });

        return Ok(new TokenResponse { Token = token });
    }
}
