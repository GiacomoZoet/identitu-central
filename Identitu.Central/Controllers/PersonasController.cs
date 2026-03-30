using Identitu.Central.DTOs;
using Identitu.Central.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Identitu.Central.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class PersonasController : ControllerBase
{
    private readonly PersonaService _personas;

    public PersonasController(PersonaService personas)
    {
        _personas = personas;
    }

    // JWT sala claim — extracted once, used in every mutating action
    private string SalaId => User.FindFirst("sala")?.Value ?? "";

    // GET /api/personas/sync?desde=2026-01-01T00:00:00Z
    // No body. Postman: add query param "desde" = "2026-01-01T00:00:00Z"
    [HttpGet("sync")]
    public async Task<IActionResult> Sync([FromQuery] DateTime desde)
    {
        if (desde == default)
            return BadRequest(new ErrorResponse
            {
                Error = "INVALID_DATE",
                Message = "Query param 'desde' is required and must be a valid UTC datetime."
            });

        var personas = await _personas.GetSyncAsync(desde);
        return Ok(personas);
    }

    // GET /api/personas/{documento}
    // No body.
    [HttpGet("{documento}")]
    public async Task<IActionResult> GetByDocumento(string documento)
    {
        var persona = await _personas.GetByDocumentoAsync(documento);
        if (persona == null)
            return NotFound(new ErrorResponse
            {
                Error = "NOT_FOUND",
                Message = "Persona not found or inactive."
            });

        return Ok(persona);
    }

    // GET /api/personas/huella/{huellaHash}
    // No body.
    [HttpGet("huella/{huellaHash}")]
    public async Task<IActionResult> GetByHuella(string huellaHash)
    {
        var persona = await _personas.GetByHuellaAsync(huellaHash);
        if (persona == null)
            return NotFound(new ErrorResponse
            {
                Error = "NOT_FOUND",
                Message = "No active persona found for this fingerprint hash."
            });

        return Ok(persona);
    }

    // POST /api/personas
    // Postman body: { "numeroDocumento": "12345678", "nombre": "Juan Perez", "huellaHash": "abc123hash" }
    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CreatePersonaRequest req)
    {
        try
        {
            var persona = await _personas.CreateAsync(req, SalaId);
            return CreatedAtAction(
                nameof(GetByDocumento),
                new { documento = persona.NumeroDocumento },
                persona);
        }
        catch (ServiceException ex) when (ex.ErrorCode is "DUPLICATE_DOCUMENTO" or "DUPLICATE_HUELLA")
        {
            return Conflict(new ErrorResponse { Error = ex.ErrorCode, Message = ex.Message });
        }
    }

    // PUT /api/personas/{documento}
    // Postman body: { "nombre": "Juan Perez Updated", "huellaHash": "newhash456" }
    // Both fields optional — send only what needs to change.
    [HttpPut("{documento}")]
    public async Task<IActionResult> Update(string documento, [FromBody] UpdatePersonaRequest req)
    {
        try
        {
            var persona = await _personas.UpdateAsync(documento, req, SalaId);
            return Ok(persona);
        }
        catch (ServiceException ex) when (ex.ErrorCode == "NOT_FOUND")
        {
            return NotFound(new ErrorResponse { Error = ex.ErrorCode, Message = ex.Message });
        }
        catch (ServiceException ex) when (ex.ErrorCode == "DUPLICATE_HUELLA")
        {
            return Conflict(new ErrorResponse { Error = ex.ErrorCode, Message = ex.Message });
        }
    }

    // DELETE /api/personas/{documento}
    // No body.
    [HttpDelete("{documento}")]
    public async Task<IActionResult> Delete(string documento)
    {
        try
        {
            await _personas.SoftDeleteAsync(documento, SalaId);
            return NoContent();
        }
        catch (ServiceException ex) when (ex.ErrorCode == "NOT_FOUND")
        {
            return NotFound(new ErrorResponse { Error = ex.ErrorCode, Message = ex.Message });
        }
        catch (ServiceException ex) when (ex.ErrorCode == "ALREADY_INACTIVE")
        {
            return Conflict(new ErrorResponse { Error = ex.ErrorCode, Message = ex.Message });
        }
    }
}
