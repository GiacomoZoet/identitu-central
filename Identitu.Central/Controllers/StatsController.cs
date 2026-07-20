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
    private const int MaxMonths = 60;
    private readonly StatsService _stats;
    private readonly ClientService _clients;

    public StatsController(StatsService stats, ClientService clients)
    {
        _stats = stats;
        _clients = clients;
    }

    // GET /api/stats/entries?from=&to=&sala=&page=&pageSize=&sex=&nationality=
    [HttpGet("entries")]
    public async Task<IActionResult> Entries(
        [FromQuery] DateTime? from, [FromQuery] DateTime? to,
        [FromQuery] string? sala, [FromQuery] int page = 1, [FromQuery] int pageSize = 50,
        [FromQuery] string? sex = null, [FromQuery] string? nationality = null)
    {
        if (from == null || to == null)
            return BadRequest(new ErrorResponse { Error = "MISSING_RANGE", Message = "from and to are required." });
        if (to < from)
            return BadRequest(new ErrorResponse { Error = "INVALID_RANGE", Message = "to must be on or after from." });
        if (!TryNormalizeDemographics(ref sex, ref nationality, out var error))
            return BadRequest(error);

        page = page < 1 ? 1 : page;
        pageSize = pageSize < 1 ? 1 : Math.Min(pageSize, MaxPageSize);

        var result = await _stats.GetEntriesAsync(from.Value, to.Value, sala, page, pageSize, sex, nationality);
        return Ok(result);
    }

    // GET /api/stats/visitors?from=&to=&sala=&q=&sex=&nationality=
    [HttpGet("visitors")]
    public async Task<IActionResult> Visitors(
        [FromQuery] DateTime? from, [FromQuery] DateTime? to,
        [FromQuery] string? sala, [FromQuery] string? q,
        [FromQuery] string? sex = null, [FromQuery] string? nationality = null)
    {
        if (from == null || to == null)
            return BadRequest(new ErrorResponse { Error = "MISSING_RANGE", Message = "from and to are required." });
        if (to < from)
            return BadRequest(new ErrorResponse { Error = "INVALID_RANGE", Message = "to must be on or after from." });
        if (!TryNormalizeDemographics(ref sex, ref nationality, out var error))
            return BadRequest(error);

        var result = await _stats.GetVisitorsAsync(from.Value, to.Value, sala, q, sex, nationality);
        return Ok(result);
    }

    // GET /api/stats/salas
    [HttpGet("salas")]
    public async Task<IActionResult> Salas()
    {
        var result = await _stats.GetSalasAsync();
        return Ok(result);
    }

    // GET /api/stats/visitors/{code}
    [HttpGet("visitors/{code}")]
    public async Task<IActionResult> VisitorProfile(string code)
    {
        var profile = await _stats.GetVisitorProfileAsync(code);
        if (profile == null)
            return NotFound(new ErrorResponse { Error = "NOT_FOUND", Message = "No entries found for this code." });

        var client = await _clients.GetByCodeAsync(code);
        if (client != null)
        {
            profile.Name = client.Name;
            profile.Surname = client.LastName;
            profile.DocumentType = client.DocumentType;
            profile.DateOfBirth = client.DateOfBirth;
            profile.Email = client.Email;
            profile.Phone = client.Phone;
        }

        return Ok(profile);
    }

    // GET /api/stats/overview?months=12&sala=&sex=&nationality=
    [HttpGet("overview")]
    public async Task<IActionResult> Overview(
        [FromQuery] int months = 12, [FromQuery] string? sala = null,
        [FromQuery] string? sex = null, [FromQuery] string? nationality = null)
    {
        if (!TryNormalizeDemographics(ref sex, ref nationality, out var error))
            return BadRequest(error);

        months = ClampMonths(months);
        var overview = await _stats.GetOverviewAsync(months, sala, null, sex, nationality);
        return Ok(overview);
    }

    // GET /api/stats/nationalities
    [HttpGet("nationalities")]
    public async Task<IActionResult> Nationalities() =>
        Ok(await _stats.GetNationalitiesAsync());

    // GET /api/stats/visitors/{code}/activity?months=12
    [HttpGet("visitors/{code}/activity")]
    public async Task<IActionResult> VisitorActivity(string code, [FromQuery] int months = 12)
    {
        months = ClampMonths(months);
        var activity = await _stats.GetVisitorActivityAsync(code, months);
        return Ok(activity);
    }

    // A window is at least one month, and capped so a caller cannot ask the server
    // to materialise an unbounded number of monthly buckets.
    private static int ClampMonths(int months) =>
        months < 1 ? 1 : Math.Min(months, MaxMonths);

    // Normalises both demographic filters in place, mirroring how ClientService
    // stores them: trimmed and upper-cased, so the dashboard's lowercase select
    // values match the stored records.
    //
    // Blank means "no filter", not "match blanks" -- the "Todas" options submit an
    // empty value. Anything else must be valid: silently ignoring a typo would show
    // an unfiltered page that looks filtered.
    private static bool TryNormalizeDemographics(
        ref string? sex, ref string? nationality, out ErrorResponse? error)
    {
        error = null;
        sex = string.IsNullOrWhiteSpace(sex) ? null : sex.Trim().ToUpperInvariant();
        nationality = string.IsNullOrWhiteSpace(nationality) ? null : nationality.Trim().ToUpperInvariant();

        if (sex is not null && sex is not ("M" or "F" or "X"))
        {
            error = new ErrorResponse { Error = "INVALID_FILTER", Message = "sex must be M, F or X." };
            return false;
        }

        if (nationality is not null &&
            !(nationality.Length == 2 && nationality.All(char.IsAsciiLetter)))
        {
            error = new ErrorResponse
            {
                Error = "INVALID_FILTER",
                Message = "nationality must be a two-letter ISO 3166-1 alpha-2 code."
            };
            return false;
        }

        return true;
    }

    // GET /api/stats/visitors/{code}/entries?page=&pageSize=
    [HttpGet("visitors/{code}/entries")]
    public async Task<IActionResult> VisitorEntries(
        string code, [FromQuery] int page = 1, [FromQuery] int pageSize = 50)
    {
        page = page < 1 ? 1 : page;
        pageSize = pageSize < 1 ? 1 : Math.Min(pageSize, MaxPageSize);

        var result = await _stats.GetEntriesByCodeAsync(code, page, pageSize);
        return Ok(result);
    }
}
