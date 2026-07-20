using Identitu.Central.DTOs;
using Identitu.Central.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Identitu.Central.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class ClientsController : ControllerBase
{
    private readonly ClientService _clients;

    public ClientsController(ClientService clients)
    {
        _clients = clients;
    }

    private string SalaId => User.FindFirst("sala")?.Value ?? "";

    // GET /api/clients/sync?desde=2026-01-01T00:00:00
    [HttpGet("sync")]
    public async Task<IActionResult> Sync([FromQuery] DateTime desde)
    {
        if (desde == default)
            return BadRequest(new ErrorResponse
            {
                Error = "INVALID_DATE",
                Message = "Query param 'desde' is required and must be a valid datetime."
            });

        var clients = await _clients.GetSyncAsync(desde);
        return Ok(clients);
    }

    // GET /api/clients?q=fern
    // Search the master client directory by name, last name, or code. Blank q returns [].
    [HttpGet]
    public async Task<IActionResult> Search([FromQuery] string? q)
    {
        var clients = await _clients.SearchAsync(q ?? "");
        return Ok(clients);
    }

    // GET /api/clients/{code}
    // GET /api/clients/{code}?desde=2026-01-01T00:00:00
    // Pass ?desde= to get changes since that timestamp piggybacked on the response
    [HttpGet("{code}")]
    public async Task<IActionResult> GetByCode(string code, [FromQuery] DateTime? desde)
    {
        var client = await _clients.GetByCodeAsync(code);
        if (client == null)
            return NotFound(new ErrorResponse
            {
                Error = "NOT_FOUND",
                Message = "Client not found or deleted."
            });

        if (desde.HasValue)
        {
            var changes = await _clients.GetSyncAsync(desde.Value);
            return Ok(new { client, changes });
        }

        return Ok(client);
    }

    // POST /api/clients/huella
    // Body: { "template": "<base64>", "desde": "2026-01-01T00:00:00" }
    [HttpPost("huella")]
    public async Task<IActionResult> GetByHuella([FromBody] HuellaRequest req)
    {
        if (string.IsNullOrWhiteSpace(req.Template))
            return BadRequest(new ErrorResponse
            {
                Error = "MISSING_TEMPLATE",
                Message = "template is required."
            });

        byte[] templateBytes;
        try
        {
            templateBytes = Convert.FromBase64String(req.Template);
        }
        catch
        {
            return BadRequest(new ErrorResponse
            {
                Error = "INVALID_TEMPLATE",
                Message = "template must be a valid base64 string."
            });
        }

        var client = await _clients.GetByFingerprintTemplateAsync(templateBytes);
        if (client == null)
            return NotFound(new ErrorResponse
            {
                Error = "NOT_FOUND",
                Message = "No client found matching this fingerprint template."
            });

        if (req.Desde.HasValue)
        {
            var changes = await _clients.GetSyncAsync(req.Desde.Value);
            return Ok(new { client, changes });
        }

        return Ok(client);
    }

    // POST /api/clients
    // Body: { "code": "00000000T", "documentType": "DNI/NIF", "name": "JOSE", "lastName": "FERNANDEZ", "dateOfBirth": "1986-03-16" }
    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CreateClientRequest req)
    {
        try
        {
            var client = await _clients.CreateAsync(req, SalaId);
            return CreatedAtAction(nameof(GetByCode), new { code = client.Code }, client);
        }
        catch (ServiceException ex) when (ex.ErrorCode == "DUPLICATE_CODE")
        {
            return Conflict(new ErrorResponse { Error = ex.ErrorCode, Message = ex.Message });
        }
        catch (ServiceException ex) when (ex.ErrorCode == "INVALID_VALUE")
        {
            return BadRequest(new ErrorResponse { Error = ex.ErrorCode, Message = ex.Message });
        }
    }

    // PUT /api/clients/{code}
    // Body: { "name": "JOSE UPDATED", "email": "jose@example.com" }  (all fields optional)
    [HttpPut("{code}")]
    public async Task<IActionResult> Update(string code, [FromBody] UpdateClientRequest req)
    {
        try
        {
            var client = await _clients.UpdateAsync(code, req, SalaId);
            return Ok(client);
        }
        catch (ServiceException ex) when (ex.ErrorCode == "NOT_FOUND")
        {
            return NotFound(new ErrorResponse { Error = ex.ErrorCode, Message = ex.Message });
        }
        catch (ServiceException ex) when (ex.ErrorCode == "INVALID_VALUE")
        {
            return BadRequest(new ErrorResponse { Error = ex.ErrorCode, Message = ex.Message });
        }
    }

    // DELETE /api/clients/{code}
    // DELETE /api/clients/{code}?desde=2026-01-01T00:00:00
    [HttpDelete("{code}")]
    public async Task<IActionResult> Delete(string code, [FromQuery] DateTime? desde)
    {
        try
        {
            await _clients.SoftDeleteAsync(code, SalaId);

            if (desde.HasValue)
            {
                var changes = await _clients.GetSyncAsync(desde.Value);
                return Ok(new { changes });
            }

            return NoContent();
        }
        catch (ServiceException ex) when (ex.ErrorCode == "NOT_FOUND")
        {
            return NotFound(new ErrorResponse { Error = ex.ErrorCode, Message = ex.Message });
        }
        catch (ServiceException ex) when (ex.ErrorCode == "ALREADY_DELETED")
        {
            return Conflict(new ErrorResponse { Error = ex.ErrorCode, Message = ex.Message });
        }
    }
}
