using Identitu.Central.DTOs;
using Identitu.Central.Services;
using Microsoft.AspNetCore.Mvc;

namespace Identitu.Central.Controllers;

[ApiController]
[Route("api/[controller]")]
public class AuthController : ControllerBase
{
    private readonly AuthService _auth;
    private readonly OwnerAuthService _ownerAuth;

    public AuthController(AuthService auth, OwnerAuthService ownerAuth)
    {
        _auth = auth;
        _ownerAuth = ownerAuth;
    }

    // POST /api/auth/token  (existing sala auth)
    [HttpPost("token")]
    public async Task<IActionResult> Token([FromBody] TokenRequest req)
    {
        var token = await _auth.ValidateAndGenerateTokenAsync(req.ApiKey, req.SalaId);

        if (token == null)
            return Unauthorized(new ErrorResponse
            {
                Error = "INVALID_CREDENTIALS",
                Message = "Invalid sala ID or API key."
            });

        return Ok(new TokenResponse { Token = token });
    }

    // POST /api/auth/owner/login
    [HttpPost("owner/login")]
    public async Task<IActionResult> OwnerLogin([FromBody] OwnerLoginRequest req)
    {
        var result = await _ownerAuth.LoginAsync(req.Login, req.Password);
        return result.Status switch
        {
            OwnerLoginStatus.Success =>
                Ok(new OwnerTokenResponse { Token = result.Token! }),
            OwnerLoginStatus.PasswordNotSet =>
                Conflict(new ErrorResponse
                {
                    Error = "PASSWORD_NOT_SET",
                    Message = "No password set for this account. Set one via /api/auth/owner/set-password."
                }),
            _ =>
                Unauthorized(new ErrorResponse
                {
                    Error = "INVALID_CREDENTIALS",
                    Message = "Invalid login or password."
                })
        };
    }

    // POST /api/auth/owner/set-password  (first-login bootstrap only)
    [HttpPost("owner/set-password")]
    public async Task<IActionResult> OwnerSetPassword([FromBody] SetPasswordRequest req)
    {
        var ok = await _ownerAuth.SetPasswordAsync(req.Login, req.NewPassword);
        if (!ok)
            return Conflict(new ErrorResponse
            {
                Error = "PASSWORD_ALREADY_SET",
                Message = "Password is already set or the account is not an owner."
            });

        return NoContent();
    }
}
