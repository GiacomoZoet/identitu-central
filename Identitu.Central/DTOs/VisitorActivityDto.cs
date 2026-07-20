namespace Identitu.Central.DTOs;

// A single visitor's activity over a fixed trailing window of N months:
// a monthly trend plus a day-of-week x hour heatmap.
public class VisitorActivityDto
{
    // "yyyy-MM" labels, oldest first, one per month in the window.
    public List<string> Months { get; set; } = new();
    // This visitor's entries per month, aligned to Months.
    public List<int> MonthlyCounts { get; set; } = new();
    // Non-zero heatmap cells (Day 0=Sunday..6=Saturday, Hour 0..23).
    public List<HeatCellDto> Heatmap { get; set; } = new();
}

public class HeatCellDto
{
    public int Day { get; set; }
    public int Hour { get; set; }
    public int Count { get; set; }
}
