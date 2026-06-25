namespace Identitu.Central.DTOs;

public class EntriesPage
{
    public int Total { get; set; }
    public int Page { get; set; }
    public int PageSize { get; set; }
    public List<EntryDto> Items { get; set; } = new();
}
