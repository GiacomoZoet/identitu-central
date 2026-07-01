using Identitu.Central.Data;
using Identitu.Central.DTOs;
using Microsoft.EntityFrameworkCore;

namespace Identitu.Central.Services;

public class StatsService
{
    private readonly AppDbContext _db;

    public StatsService(AppDbContext db) => _db = db;

    public async Task<EntriesPage> GetEntriesAsync(
        DateTime from, DateTime to, string? sala, int page, int pageSize)
    {
        var query = _db.ControlStatics.Where(c => c.Fecha >= from && c.Fecha <= to);
        if (!string.IsNullOrWhiteSpace(sala))
            query = query.Where(c => c.Evento == sala);

        var total = await query.CountAsync();

        var items = await query
            .OrderByDescending(c => c.Fecha)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(c => new EntryDto
            {
                Id = c.Id,
                Fecha = c.Fecha,
                Code = c.Code,
                Name = c.Name,
                Surname = c.Surname,
                Sala = c.Evento,
                TipoDocumento = c.TipoDocumento,
                Tipo = c.Tipo
            })
            .ToListAsync();

        return new EntriesPage { Total = total, Page = page, PageSize = pageSize, Items = items };
    }

    public async Task<List<VisitorDto>> GetVisitorsAsync(DateTime from, DateTime to, string? sala, string? q = null)
    {
        var searching = !string.IsNullOrWhiteSpace(q);
        // A search finds a visitor no matter when they were last seen, so the date
        // range only bounds the default (unsearched) activity listing.
        var query = searching
            ? _db.ControlStatics.AsQueryable()
            : _db.ControlStatics.Where(c => c.Fecha >= from && c.Fecha <= to);
        if (!string.IsNullOrWhiteSpace(sala))
            query = query.Where(c => c.Evento == sala);
        // Each whitespace-separated term must match some column, so a "name surname"
        // query works even though name and surname live in different columns.
        foreach (var term in SearchQuery.Terms(q))
        {
            var t = term;
            query = query.Where(c =>
                c.Name.ToLower().Contains(t) ||
                c.Surname.ToLower().Contains(t) ||
                c.Code.ToLower().Contains(t));
        }

        // Scanner data is noisy: the same person shows up under slightly different
        // spellings (a dropped first letter, or O<->0 OCR slips). Group by the exact
        // name+surname spelling first, then per code keep the most frequent spelling
        // as the representative — the correct name is reliably the dominant variant.
        var variants = await query
            .GroupBy(c => new { c.Code, c.Name, c.Surname })
            .Select(g => new
            {
                g.Key.Code,
                g.Key.Name,
                g.Key.Surname,
                Count = g.Count(),
                FirstSeen = g.Min(x => x.Fecha),
                LastSeen = g.Max(x => x.Fecha)
            })
            .ToListAsync();

        return variants
            .GroupBy(v => v.Code)
            .Select(g =>
            {
                var (name, surname) = PickDominantSpelling(g.Select(v => ((string?)v.Name, (string?)v.Surname, v.Count)));
                return new VisitorDto
                {
                    Code = g.Key,
                    Name = name ?? "",
                    Surname = surname ?? "",
                    EntryCount = g.Sum(v => v.Count),
                    FirstSeen = g.Min(v => v.FirstSeen),
                    LastSeen = g.Max(v => v.LastSeen)
                };
            })
            .OrderByDescending(v => v.EntryCount)
            .ToList();
    }

    public async Task<VisitorProfileDto?> GetVisitorProfileAsync(string code)
    {
        var rows = await _db.ControlStatics.Where(c => c.Code == code).ToListAsync();
        if (rows.Count == 0) return null;

        // Same "dominant spelling" trick as GetVisitorsAsync: scanner data is noisy,
        // so the most frequent name/surname spelling is the display-name fallback
        // used when there's no registered Client record to prefer instead.
        var dominant = PickDominantSpelling(
            rows.GroupBy(r => new { r.Name, r.Surname })
                .Select(g => ((string?)g.Key.Name, (string?)g.Key.Surname, Count: g.Count())));

        var bySala = rows
            .GroupBy(r => r.Evento)
            .Select(g => new SalaCountDto { Sala = g.Key, Count = g.Count() })
            .OrderByDescending(s => s.Count)
            .ThenBy(s => s.Sala, StringComparer.Ordinal)
            .ToList();

        return new VisitorProfileDto
        {
            Code = code,
            Name = dominant.Name ?? "",
            Surname = dominant.Surname ?? "",
            TotalEntries = rows.Count,
            FirstSeen = rows.Min(r => r.Fecha),
            LastSeen = rows.Max(r => r.Fecha),
            BySala = bySala
        };
    }

    public async Task<EntriesPage> GetEntriesByCodeAsync(string code, int page, int pageSize)
    {
        var query = _db.ControlStatics.Where(c => c.Code == code);

        var total = await query.CountAsync();

        var items = await query
            .OrderByDescending(c => c.Fecha)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(c => new EntryDto
            {
                Id = c.Id,
                Fecha = c.Fecha,
                Code = c.Code,
                Name = c.Name,
                Surname = c.Surname,
                Sala = c.Evento,
                TipoDocumento = c.TipoDocumento,
                Tipo = c.Tipo
            })
            .ToListAsync();

        return new EntriesPage { Total = total, Page = page, PageSize = pageSize, Items = items };
    }

    public async Task<List<string>> GetSalasAsync() =>
        await _db.ControlStatics
            .Select(c => c.Evento)
            .Distinct()
            .OrderBy(e => e)
            .ToListAsync();

    // Scanner data is noisy: the same person can appear under several name/surname
    // spellings. Given the observed variants and their occurrence counts, picks the
    // most frequent one as the display-name representative — ties broken by the more
    // complete spelling, then deterministically by name.
    private static (string? Name, string? Surname) PickDominantSpelling(
        IEnumerable<(string? Name, string? Surname, int Count)> variants) =>
        variants
            .OrderByDescending(v => v.Count)
            .ThenByDescending(v => (v.Name + v.Surname).Length)
            .ThenBy(v => v.Name, StringComparer.Ordinal)
            .Select(v => (v.Name, v.Surname))
            .First();
}
