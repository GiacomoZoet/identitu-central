using Identitu.Central.Data;
using Identitu.Central.DTOs;
using Identitu.Central.Models;
using Microsoft.EntityFrameworkCore;

namespace Identitu.Central.Services;

public class StatsService
{
    private const int TopVisitorsLimit = 10;

    private readonly AppDbContext _db;

    public StatsService(AppDbContext db) => _db = db;

    // Sex and nationality live on the client record, not on the access log, so a
    // demographic filter resolves the matching codes through `clients` and narrows
    // the log to them.
    //
    // A consequence worth knowing: filtering on a person attribute can only include
    // people we hold that attribute for, so visitors who were only ever scanned --
    // with no client record -- drop out entirely. That is intended; the alternative
    // would leak unknown-demographic visitors into every filtered result. Unfiltered
    // queries still return them.
    private IQueryable<ControlStatic> ApplyDemographics(
        IQueryable<ControlStatic> query, string? sex, string? nationality)
    {
        var hasSex = !string.IsNullOrWhiteSpace(sex);
        var hasNationality = !string.IsNullOrWhiteSpace(nationality);
        if (!hasSex && !hasNationality) return query;

        var clients = _db.Clients.Where(c => c.Deleted == Client.NotDeletedSentinel);
        if (hasSex) clients = clients.Where(c => c.Sex == sex);
        if (hasNationality) clients = clients.Where(c => c.Nationality == nationality);

        var codes = clients.Select(c => c.Code);
        return query.Where(c => codes.Contains(c.Code));
    }

    public async Task<EntriesPage> GetEntriesAsync(
        DateTime from, DateTime to, string? sala, int page, int pageSize,
        string? sex = null, string? nationality = null)
    {
        var query = _db.ControlStatics.Where(c => c.Fecha >= from && c.Fecha <= to);
        if (!string.IsNullOrWhiteSpace(sala))
            query = query.Where(c => c.Sala == sala);
        query = ApplyDemographics(query, sex, nationality);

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
                Sala = c.Sala,
                TipoDocumento = c.TipoDocumento,
                Tipo = c.Tipo
            })
            .ToListAsync();

        return new EntriesPage { Total = total, Page = page, PageSize = pageSize, Items = items };
    }

    public async Task<List<VisitorDto>> GetVisitorsAsync(
        DateTime from, DateTime to, string? sala, string? q = null,
        string? sex = null, string? nationality = null)
    {
        var searching = !string.IsNullOrWhiteSpace(q);
        // A search finds a visitor no matter when they were last seen, so the date
        // range only bounds the default (unsearched) activity listing.
        var query = searching
            ? _db.ControlStatics.AsQueryable()
            : _db.ControlStatics.Where(c => c.Fecha >= from && c.Fecha <= to);
        if (!string.IsNullOrWhiteSpace(sala))
            query = query.Where(c => c.Sala == sala);
        query = ApplyDemographics(query, sex, nationality);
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
            .GroupBy(r => r.Sala)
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
                Sala = c.Sala,
                TipoDocumento = c.TipoDocumento,
                Tipo = c.Tipo
            })
            .ToListAsync();

        return new EntriesPage { Total = total, Page = page, PageSize = pageSize, Items = items };
    }

    // Only the codes actually held on live client records, so the dashboard's
    // nationality filter never offers an option that matches nothing.
    public async Task<List<string>> GetNationalitiesAsync() =>
        await _db.Clients
            .Where(c => c.Deleted == Client.NotDeletedSentinel && c.Nationality != "")
            .Select(c => c.Nationality)
            .Distinct()
            .OrderBy(n => n)
            .ToListAsync();

    // Rows predating multi-sala support have a blank sala; they would otherwise
    // show up as an unselectable empty option in the dashboard filter.
    public async Task<List<string>> GetSalasAsync() =>
        await _db.ControlStatics
            .Where(c => c.Sala != "")
            .Select(c => c.Sala)
            .Distinct()
            .OrderBy(s => s)
            .ToListAsync();

    // Charts use a fixed trailing window of whole calendar months, independent of
    // the tables' date-range picker. `asOf` is injectable so the window is testable
    // without freezing the clock.
    public async Task<OverviewDto> GetOverviewAsync(
        int months, string? sala, DateTime? asOf = null,
        string? sex = null, string? nationality = null)
    {
        var (labels, start) = MonthWindow(months, asOf);

        var query = _db.ControlStatics.Where(c => c.Fecha >= start);
        if (!string.IsNullOrWhiteSpace(sala))
            query = query.Where(c => c.Sala == sala);
        query = ApplyDemographics(query, sex, nationality);
        var rows = await query.ToListAsync();

        var index = labels
            .Select((label, i) => (label, i))
            .ToDictionary(x => x.label, x => x.i);

        var totals = new int[labels.Count];
        foreach (var r in rows)
            totals[index[MonthLabel(r.Fecha)]]++;

        var series = rows
            .GroupBy(r => r.Sala)
            .Select(g =>
            {
                var counts = new int[labels.Count];
                foreach (var r in g)
                    counts[index[MonthLabel(r.Fecha)]]++;
                return new SalaSeriesDto { Sala = g.Key, Counts = counts.ToList() };
            })
            .OrderBy(s => s.Sala, StringComparer.Ordinal)
            .ToList();

        var salaTotals = rows
            .GroupBy(r => r.Sala)
            .Select(g => new SalaCountDto { Sala = g.Key, Count = g.Count() })
            .OrderByDescending(s => s.Count)
            .ThenBy(s => s.Sala, StringComparer.Ordinal)
            .ToList();

        var topVisitors = rows
            .GroupBy(r => r.Code)
            .Select(g =>
            {
                var (name, surname) = PickDominantSpelling(
                    g.GroupBy(r => new { r.Name, r.Surname })
                     .Select(v => ((string?)v.Key.Name, (string?)v.Key.Surname, Count: v.Count())));
                return new TopVisitorDto
                {
                    Code = g.Key,
                    Name = name ?? "",
                    Surname = surname ?? "",
                    Count = g.Count()
                };
            })
            .OrderByDescending(v => v.Count)
            .ThenBy(v => v.Code, StringComparer.Ordinal)
            .Take(TopVisitorsLimit)
            .ToList();

        return new OverviewDto
        {
            Months = labels,
            Totals = totals.ToList(),
            Series = series,
            SalaTotals = salaTotals,
            TopVisitors = topVisitors
        };
    }

    public async Task<VisitorActivityDto> GetVisitorActivityAsync(
        string code, int months, DateTime? asOf = null)
    {
        var (labels, start) = MonthWindow(months, asOf);

        var rows = await _db.ControlStatics
            .Where(c => c.Code == code && c.Fecha >= start)
            .ToListAsync();

        var index = labels
            .Select((label, i) => (label, i))
            .ToDictionary(x => x.label, x => x.i);

        var monthly = new int[labels.Count];
        foreach (var r in rows)
            monthly[index[MonthLabel(r.Fecha)]]++;

        // Only non-zero cells: a full 7x24 grid would be 168 mostly-empty entries
        // per response, and the heatmap renders absent cells as empty anyway.
        var heatmap = rows
            .GroupBy(r => new { Day = (int)r.Fecha.DayOfWeek, r.Fecha.Hour })
            .Select(g => new HeatCellDto { Day = g.Key.Day, Hour = g.Key.Hour, Count = g.Count() })
            .OrderBy(c => c.Day)
            .ThenBy(c => c.Hour)
            .ToList();

        return new VisitorActivityDto
        {
            Months = labels,
            MonthlyCounts = monthly.ToList(),
            Heatmap = heatmap
        };
    }

    // The trailing window of `months` whole calendar months ending with the month
    // containing `asOf`, as "yyyy-MM" labels oldest first, plus the inclusive start
    // instant callers filter on.
    private static (List<string> Labels, DateTime Start) MonthWindow(int months, DateTime? asOf)
    {
        var now = asOf ?? DateTime.Now;
        var firstOfCurrent = new DateTime(now.Year, now.Month, 1);
        var start = firstOfCurrent.AddMonths(-(months - 1));

        var labels = Enumerable.Range(0, months)
            .Select(i => MonthLabel(start.AddMonths(i)))
            .ToList();

        return (labels, start);
    }

    private static string MonthLabel(DateTime d) => $"{d.Year:D4}-{d.Month:D2}";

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
