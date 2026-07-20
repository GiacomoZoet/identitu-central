using Identitu.Central.Data;
using Identitu.Central.Models;
using Identitu.Central.Services;
using Microsoft.EntityFrameworkCore;

namespace Identitu.Central.Tests.Services;

public class StatsServiceChartsTests
{
    private static AppDbContext CreateContext() =>
        new(new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options);

    private static ControlStatic Entry(string code, DateTime fecha, string sala, string name = "N", string surname = "S") =>
        new() { Code = code, Fecha = fecha, Sala = sala, Name = name, Surname = surname };

    // asOf 2026-03-15, 3 months => window is Jan, Feb, Mar 2026.
    private static readonly DateTime AsOf = new(2026, 3, 15, 12, 0, 0);

    [Fact]
    public async Task GetOverview_BuildsMonthLabelsAndTotalsAlignedOldestFirst()
    {
        using var ctx = CreateContext();
        ctx.ControlStatics.AddRange(
            Entry("a", new DateTime(2026, 1, 10), "Sala1"),
            Entry("b", new DateTime(2026, 1, 20), "Sala1"),
            Entry("c", new DateTime(2026, 3, 1), "Sala1"));
        await ctx.SaveChangesAsync();

        var o = await new StatsService(ctx).GetOverviewAsync(3, null, AsOf);

        Assert.Equal(new[] { "2026-01", "2026-02", "2026-03" }, o.Months);
        Assert.Equal(new[] { 2, 0, 1 }, o.Totals);
    }

    [Fact]
    public async Task GetOverview_ExcludesEntriesOlderThanWindow()
    {
        using var ctx = CreateContext();
        ctx.ControlStatics.AddRange(
            Entry("a", new DateTime(2025, 12, 31), "Sala1"), // just before window
            Entry("b", new DateTime(2026, 2, 1), "Sala1"));
        await ctx.SaveChangesAsync();

        var o = await new StatsService(ctx).GetOverviewAsync(3, null, AsOf);

        Assert.Equal(1, o.Totals.Sum());
        Assert.Equal(new[] { 0, 1, 0 }, o.Totals);
    }

    [Fact]
    public async Task GetOverview_SeriesHasPerSalaCountsAlignedToMonths()
    {
        using var ctx = CreateContext();
        ctx.ControlStatics.AddRange(
            Entry("a", new DateTime(2026, 1, 5), "Sala1"),
            Entry("b", new DateTime(2026, 3, 5), "Sala1"),
            Entry("c", new DateTime(2026, 2, 5), "Sala2"));
        await ctx.SaveChangesAsync();

        var o = await new StatsService(ctx).GetOverviewAsync(3, null, AsOf);

        var s1 = o.Series.Single(s => s.Sala == "Sala1");
        var s2 = o.Series.Single(s => s.Sala == "Sala2");
        Assert.Equal(new[] { 1, 0, 1 }, s1.Counts);
        Assert.Equal(new[] { 0, 1, 0 }, s2.Counts);
    }

    [Fact]
    public async Task GetOverview_SalaTotalsSortedByCountDescending()
    {
        using var ctx = CreateContext();
        ctx.ControlStatics.AddRange(
            Entry("a", new DateTime(2026, 1, 5), "Sala1"),
            Entry("b", new DateTime(2026, 2, 5), "Sala2"),
            Entry("c", new DateTime(2026, 2, 6), "Sala2"),
            Entry("d", new DateTime(2026, 3, 5), "Sala2"));
        await ctx.SaveChangesAsync();

        var o = await new StatsService(ctx).GetOverviewAsync(3, null, AsOf);

        Assert.Equal("Sala2", o.SalaTotals[0].Sala);
        Assert.Equal(3, o.SalaTotals[0].Count);
        Assert.Equal("Sala1", o.SalaTotals[1].Sala);
        Assert.Equal(1, o.SalaTotals[1].Count);
    }

    [Fact]
    public async Task GetOverview_TopVisitorsRankedByCountWithDominantSpelling()
    {
        using var ctx = CreateContext();
        // "a" visits 3x (one garbled scan), "b" visits once.
        ctx.ControlStatics.AddRange(
            Entry("a", new DateTime(2026, 1, 1), "Sala1", name: "LUIS", surname: "RUIZ"),
            Entry("a", new DateTime(2026, 1, 2), "Sala1", name: "LUIS", surname: "RUIZ"),
            Entry("a", new DateTime(2026, 1, 3), "Sala1", name: "UIS", surname: "UIZ"),
            Entry("b", new DateTime(2026, 2, 1), "Sala1", name: "MARIA", surname: "LOPEZ"));
        await ctx.SaveChangesAsync();

        var o = await new StatsService(ctx).GetOverviewAsync(3, null, AsOf);

        Assert.Equal("a", o.TopVisitors[0].Code);
        Assert.Equal(3, o.TopVisitors[0].Count);
        Assert.Equal("LUIS", o.TopVisitors[0].Name);
        Assert.Equal("RUIZ", o.TopVisitors[0].Surname);
        Assert.Equal("b", o.TopVisitors[1].Code);
    }

    [Fact]
    public async Task GetOverview_SalaFilterScopesEverything()
    {
        using var ctx = CreateContext();
        ctx.ControlStatics.AddRange(
            Entry("a", new DateTime(2026, 1, 5), "Sala1"),
            Entry("b", new DateTime(2026, 2, 5), "Sala2"));
        await ctx.SaveChangesAsync();

        var o = await new StatsService(ctx).GetOverviewAsync(3, "Sala1", AsOf);

        Assert.Equal(1, o.Totals.Sum());
        Assert.Equal("Sala1", Assert.Single(o.SalaTotals).Sala);
        Assert.Equal("Sala1", Assert.Single(o.Series).Sala);
        Assert.Equal("a", Assert.Single(o.TopVisitors).Code);
    }

    [Fact]
    public async Task GetVisitorActivity_MonthlyCountsAlignedToMonthsForThatCodeOnly()
    {
        using var ctx = CreateContext();
        ctx.ControlStatics.AddRange(
            Entry("a", new DateTime(2026, 1, 5), "Sala1"),
            Entry("a", new DateTime(2026, 1, 6), "Sala1"),
            Entry("a", new DateTime(2026, 3, 2), "Sala1"),
            Entry("b", new DateTime(2026, 2, 2), "Sala1")); // different code, ignored
        await ctx.SaveChangesAsync();

        var act = await new StatsService(ctx).GetVisitorActivityAsync("a", 3, AsOf);

        Assert.Equal(new[] { "2026-01", "2026-02", "2026-03" }, act.Months);
        Assert.Equal(new[] { 2, 0, 1 }, act.MonthlyCounts);
    }

    [Fact]
    public async Task GetVisitorActivity_HeatmapBucketsByDayOfWeekAndHour()
    {
        using var ctx = CreateContext();
        // 2026-01-05 is a Monday (DayOfWeek Monday = 1).
        ctx.ControlStatics.AddRange(
            Entry("a", new DateTime(2026, 1, 5, 9, 30, 0), "Sala1"),
            Entry("a", new DateTime(2026, 1, 12, 9, 45, 0), "Sala1"), // also Monday 09h
            Entry("a", new DateTime(2026, 1, 6, 14, 0, 0), "Sala1")); // Tuesday 14h
        await ctx.SaveChangesAsync();

        var act = await new StatsService(ctx).GetVisitorActivityAsync("a", 3, AsOf);

        var mon9 = act.Heatmap.Single(c => c.Day == 1 && c.Hour == 9);
        Assert.Equal(2, mon9.Count);
        var tue14 = act.Heatmap.Single(c => c.Day == 2 && c.Hour == 14);
        Assert.Equal(1, tue14.Count);
        Assert.Equal(2, act.Heatmap.Count); // only non-zero cells
    }

    [Fact]
    public async Task GetVisitorActivity_UnknownCode_ReturnsZeroedButShapedResult()
    {
        using var ctx = CreateContext();
        ctx.ControlStatics.Add(Entry("a", new DateTime(2026, 1, 1), "Sala1"));
        await ctx.SaveChangesAsync();

        var act = await new StatsService(ctx).GetVisitorActivityAsync("nobody", 3, AsOf);

        Assert.Equal(3, act.Months.Count);
        Assert.Equal(new[] { 0, 0, 0 }, act.MonthlyCounts);
        Assert.Empty(act.Heatmap);
    }
}
