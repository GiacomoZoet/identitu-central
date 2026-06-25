using Identitu.Central.DTOs;
using Identitu.Central.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Identitu.Central.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize(Policy = "Owner")]
public class StatsController : ControllerBase
{
    private const int MaxPageSize = 200;
    private readonly StatsService _stats;

    public StatsController(StatsService stats) => _stats = stats;

    // GET /api/stats/entries?from=&to=&sala=&page=&pageSize=
    [HttpGet("entries")]
    public async Task<IActionResult> Entries(
        [FromQuery] DateTime? from, [FromQuery] DateTime? to,
        [FromQuery] string? sala, [FromQuery] int page = 1, [FromQuery] int pageSize = 50)
    {
        if (from == null || to == null)
            return BadRequest(new ErrorResponse { Error = "MISSING_RANGE", Message = "from and to are required." });
        if (to < from)
            return BadRequest(new ErrorResponse { Error = "INVALID_RANGE", Message = "to must be on or after from." });

        page = page < 1 ? 1 : page;
        pageSize = pageSize < 1 ? 1 : Math.Min(pageSize, MaxPageSize);

        var result = await _stats.GetEntriesAsync(from.Value, to.Value, sala, page, pageSize);
        return Ok(result);
    }

    // GET /api/stats/visitors?from=&to=&sala=
    [HttpGet("visitors")]
    public async Task<IActionResult> Visitors(
        [FromQuery] DateTime? from, [FromQuery] DateTime? to, [FromQuery] string? sala)
    {
        if (from == null || to == null)
            return BadRequest(new ErrorResponse { Error = "MISSING_RANGE", Message = "from and to are required." });
        if (to < from)
            return BadRequest(new ErrorResponse { Error = "INVALID_RANGE", Message = "to must be on or after from." });

        var result = await _stats.GetVisitorsAsync(from.Value, to.Value, sala);
        return Ok(result);
    }

    // GET /api/stats/salas
    [HttpGet("salas")]
    public async Task<IActionResult> Salas()
    {
        var result = await _stats.GetSalasAsync();
        return Ok(result);
    }
}
