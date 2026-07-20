namespace Identitu.Central.DTOs;

// Aggregated stats for the main dashboard's chart section, computed over a
// fixed trailing window of N months.
public class OverviewDto
{
    // "yyyy-MM" labels, oldest first, one per month in the window.
    public List<string> Months { get; set; } = new();
    // Total entries per month, aligned to Months.
    public List<int> Totals { get; set; } = new();
    // Per-sala counts per month (for the grouped month-over-month comparison).
    public List<SalaSeriesDto> Series { get; set; } = new();
    // Window totals per sala (for the pie/donut), highest first.
    public List<SalaCountDto> SalaTotals { get; set; } = new();
    // Most frequent visitors in the window (for the top-visitors bars).
    public List<TopVisitorDto> TopVisitors { get; set; } = new();
}

public class SalaSeriesDto
{
    public string Sala { get; set; } = "";
    // Counts aligned to OverviewDto.Months.
    public List<int> Counts { get; set; } = new();
}

public class TopVisitorDto
{
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public string Surname { get; set; } = "";
    public int Count { get; set; }
}
