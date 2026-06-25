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

    public async Task<List<VisitorDto>> GetVisitorsAsync(DateTime from, DateTime to, string? sala)
    {
        var query = _db.ControlStatics.Where(c => c.Fecha >= from && c.Fecha <= to);
        if (!string.IsNullOrWhiteSpace(sala))
            query = query.Where(c => c.Evento == sala);

        return await query
            .GroupBy(c => c.Code)
            .Select(g => new VisitorDto
            {
                Code = g.Key,
                Name = g.Max(x => x.Name) ?? "",
                Surname = g.Max(x => x.Surname) ?? "",
                EntryCount = g.Count(),
                FirstSeen = g.Min(x => x.Fecha),
                LastSeen = g.Max(x => x.Fecha)
            })
            .OrderByDescending(v => v.EntryCount)
            .ToListAsync();
    }

    public async Task<List<string>> GetSalasAsync() =>
        await _db.ControlStatics
            .Select(c => c.Evento)
            .Distinct()
            .OrderBy(e => e)
            .ToListAsync();
}
