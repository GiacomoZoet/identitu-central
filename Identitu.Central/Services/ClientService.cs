using Identitu.Central.Data;
using Identitu.Central.DTOs;
using Identitu.Central.Models;
using Microsoft.EntityFrameworkCore;

namespace Identitu.Central.Services;

public class ClientService
{
    private readonly AppDbContext _db;

    public ClientService(AppDbContext db)
    {
        _db = db;
    }

    private const int SearchLimit = 200;

    // Search the master client directory by name, last name, or code.
    // Case-insensitive substring match; excludes deleted clients. Blank query returns nothing.
    public async Task<List<ClientDto>> SearchAsync(string q)
    {
        var terms = SearchQuery.Terms(q);
        if (terms.Length == 0)
            return new List<ClientDto>();

        var query = _db.Clients.Where(c => c.Deleted == Client.NotDeletedSentinel);
        // Each term must match some column, so a "name surname" query spans columns.
        foreach (var term in terms)
        {
            var t = term;
            query = query.Where(c =>
                c.Name.ToLower().Contains(t) ||
                c.LastName.ToLower().Contains(t) ||
                c.Code.ToLower().Contains(t));
        }

        var clients = await query.Take(SearchLimit).ToListAsync();
        return clients.Select(ClientDto.From).ToList();
    }

    public async Task<ClientDto?> GetByCodeAsync(string code)
    {
        var client = await _db.Clients
            .FirstOrDefaultAsync(c => c.Code == code && c.Deleted == Client.NotDeletedSentinel);
        return client == null ? null : ClientDto.From(client);
    }

    // Exact byte match against fingers_sp.template — temporary until fuzzy matching is implemented
    public async Task<ClientDto?> GetByFingerprintTemplateAsync(byte[] template)
    {
        var finger = await _db.FingersSp
            .FirstOrDefaultAsync(f => f.Template != null && f.Template.SequenceEqual(template));
        if (finger == null) return null;
        return await GetByCodeAsync(finger.IdCode);
    }

    // Blank is the "unknown" value for both fields, so it always passes — that is how
    // a wrongly-entered value gets cleared. Anything else must match the stored
    // vocabulary, since a typo here would silently make the client unfilterable.
    private static string NormalizeSex(string value)
    {
        var sex = value.Trim().ToUpperInvariant();
        if (sex.Length > 0 && sex is not ("M" or "F" or "X"))
            throw new ServiceException("INVALID_VALUE", "sex must be M, F or X.");
        return sex;
    }

    private static string NormalizeNationality(string value)
    {
        var nationality = value.Trim().ToUpperInvariant();
        if (nationality.Length > 0 && !(nationality.Length == 2 && nationality.All(char.IsAsciiLetter)))
            throw new ServiceException("INVALID_VALUE", "nationality must be a two-letter ISO 3166-1 alpha-2 code.");
        return nationality;
    }

    public async Task<ClientDto> CreateAsync(CreateClientRequest req, string createdBy)
    {
        if (await _db.Clients.AnyAsync(c => c.Code == req.Code))
            throw new ServiceException("DUPLICATE_CODE", "A client with this code already exists.");

        var client = new Client
        {
            Code = req.Code,
            DocumentType = req.DocumentType,
            Name = req.Name,
            LastName = req.LastName,
            DateOfBirth = req.DateOfBirth,
            Sex = NormalizeSex(req.Sex),
            Nationality = NormalizeNationality(req.Nationality),
            Comments = req.Comments,
            Email = req.Email,
            Phone = req.Phone,
            Code2 = req.Code2,
            Document2Type = req.Document2Type,
            CreatedBy = createdBy,
            Created = DateTime.Now,
            Modified = DateTime.Now
        };

        _db.Clients.Add(client);
        await _db.SaveChangesAsync();
        return ClientDto.From(client);
    }

    public async Task<ClientDto> UpdateAsync(string code, UpdateClientRequest req, string modifiedBy)
    {
        var client = await _db.Clients
            .FirstOrDefaultAsync(c => c.Code == code && c.Deleted == Client.NotDeletedSentinel)
            ?? throw new ServiceException("NOT_FOUND", "Client not found or deleted.");

        if (req.DocumentType != null) client.DocumentType = req.DocumentType;
        if (req.Name != null) client.Name = req.Name;
        if (req.LastName != null) client.LastName = req.LastName;
        if (req.DateOfBirth.HasValue) client.DateOfBirth = req.DateOfBirth.Value;
        if (req.Sex != null) client.Sex = NormalizeSex(req.Sex);
        if (req.Nationality != null) client.Nationality = NormalizeNationality(req.Nationality);
        if (req.Comments != null) client.Comments = req.Comments;
        if (req.Email != null) client.Email = req.Email;
        if (req.Phone != null) client.Phone = req.Phone;
        if (req.Code2 != null) client.Code2 = req.Code2;
        if (req.Document2Type != null) client.Document2Type = req.Document2Type;
        client.Modified = DateTime.Now;

        await _db.SaveChangesAsync();
        return ClientDto.From(client);
    }

    public async Task SoftDeleteAsync(string code, string deletedBy)
    {
        var client = await _db.Clients
            .FirstOrDefaultAsync(c => c.Code == code)
            ?? throw new ServiceException("NOT_FOUND", "Client not found.");

        if (client.Deleted != Client.NotDeletedSentinel)
            throw new ServiceException("ALREADY_DELETED", "Client is already deleted.");

        client.Deleted = DateTime.Now;
        client.Modified = DateTime.Now;
        await _db.SaveChangesAsync();
    }

    // Sync: returns all clients modified after `desde` (including deleted ones)
    public async Task<List<ClientDto>> GetSyncAsync(DateTime desde)
    {
        var clients = await _db.Clients
            .Where(c => c.Modified > desde)
            .ToListAsync();
        return clients.Select(ClientDto.From).ToList();
    }
}
