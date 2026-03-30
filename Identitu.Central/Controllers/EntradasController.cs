using Identitu.Central.DTOs;
using Identitu.Central.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Identitu.Central.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class EntradasController : ControllerBase
{
    private readonly EntradaService _entradas;

    public EntradasController(EntradaService entradas)
    {
        _entradas = entradas;
    }

    private string SalaId => User.FindFirst("sala")?.Value ?? "";

    // POST /api/entradas
    // Postman body: { "numeroDocumento": "12345678", "ultimaSincronizacionLocal": "2026-03-29T10:00:00Z" }
    [HttpPost]
    public async Task<IActionResult> Post([FromBody] EntradaRequest req)
    {
        if (string.IsNullOrWhiteSpace(req.NumeroDocumento))
            return BadRequest(new ErrorResponse
            {
                Error = "MISSING_DOCUMENTO",
                Message = "numeroDocumento is required."
            });

        var result = await _entradas.ProcessEntradaAsync(req, SalaId);
        return Ok(result);
    }
}
