using Microsoft.AspNetCore.Mvc;

namespace Identitu.Central.Controllers;

// Only available when running in Development — never exposed in production
[ApiController]
[Route("api/dev")]
public class DevController : ControllerBase
{
    private readonly IWebHostEnvironment _env;

    public DevController(IWebHostEnvironment env)
    {
        _env = env;
    }

    // GET /api/dev/hash?value=your-raw-key
    // Returns the BCrypt hash you paste into appsettings.Development.json
    [HttpGet("hash")]
    public IActionResult Hash([FromQuery] string value)
    {
        if (!_env.IsDevelopment())
            return NotFound();

        if (string.IsNullOrWhiteSpace(value))
            return BadRequest("Provide ?value=your-key");

        return Ok(new { hash = BCrypt.Net.BCrypt.HashPassword(value) });
    }
}
