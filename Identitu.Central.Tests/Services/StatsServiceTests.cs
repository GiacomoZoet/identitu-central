using Identitu.Central.Data;
using Identitu.Central.Models;
using Identitu.Central.Services;
using Microsoft.EntityFrameworkCore;

namespace Identitu.Central.Tests.Services;

public class StatsServiceTests
{
    private static AppDbContext CreateContext() =>
        new(new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options);

    private static ControlStatic Entry(string code, DateTime fecha, string sala, string name = "N", string surname = "S") =>
        new() { Code = code, Fecha = fecha, Evento = sala, Name = name, Surname = surname };

    [Fact]
    public async Task GetEntries_FiltersByDateRangeInclusive()
    {
        using var ctx = CreateContext();
        ctx.ControlStatics.AddRange(
            Entry("a", new DateTime(2026, 1, 1), "Sala1"),
            Entry("b", new DateTime(2026, 1, 5), "Sala1"),
            Entry("c", new DateTime(2026, 1, 10), "Sala1"));
        await ctx.SaveChangesAsync();

        var page = await new StatsService(ctx).GetEntriesAsync(
            new DateTime(2026, 1, 1), new DateTime(2026, 1, 5), null, 1, 50);

        Assert.Equal(2, page.Total);
        Assert.Equal(2, page.Items.Count);
    }

    [Fact]
    public async Task GetEntries_FiltersBySalaAndOrdersNewestFirst()
    {
        using var ctx = CreateContext();
        ctx.ControlStatics.AddRange(
            Entry("a", new DateTime(2026, 1, 1), "Sala1"),
            Entry("b", new DateTime(2026, 1, 2), "Sala2"),
            Entry("c", new DateTime(2026, 1, 3), "Sala1"));
        await ctx.SaveChangesAsync();

        var page = await new StatsService(ctx).GetEntriesAsync(
            new DateTime(2026, 1, 1), new DateTime(2026, 1, 31), "Sala1", 1, 50);

        Assert.Equal(2, page.Total);
        Assert.Equal("c", page.Items[0].Code); // newest first
        Assert.Equal("Sala1", page.Items[0].Sala);
    }

    [Fact]
    public async Task GetEntries_Paginates()
    {
        using var ctx = CreateContext();
        for (int i = 0; i < 5; i++)
            ctx.ControlStatics.Add(Entry($"u{i}", new DateTime(2026, 1, 1).AddMinutes(i), "Sala1"));
        await ctx.SaveChangesAsync();

        var page2 = await new StatsService(ctx).GetEntriesAsync(
            new DateTime(2026, 1, 1), new DateTime(2026, 1, 2), null, 2, 2);

        Assert.Equal(5, page2.Total);
        Assert.Equal(2, page2.Page);
        Assert.Equal(2, page2.Items.Count);
    }

    [Fact]
    public async Task GetVisitors_GroupsByCodeWithCountsAndBounds()
    {
        using var ctx = CreateContext();
        ctx.ControlStatics.AddRange(
            Entry("a", new DateTime(2026, 1, 1, 9, 0, 0), "Sala1"),
            Entry("a", new DateTime(2026, 1, 3, 9, 0, 0), "Sala1"),
            Entry("b", new DateTime(2026, 1, 2, 9, 0, 0), "Sala1"));
        await ctx.SaveChangesAsync();

        var visitors = await new StatsService(ctx).GetVisitorsAsync(
            new DateTime(2026, 1, 1), new DateTime(2026, 1, 31), null);

        Assert.Equal(2, visitors.Count);
        var a = visitors.Single(v => v.Code == "a");
        Assert.Equal(2, a.EntryCount);
        Assert.Equal(new DateTime(2026, 1, 1, 9, 0, 0), a.FirstSeen);
        Assert.Equal(new DateTime(2026, 1, 3, 9, 0, 0), a.LastSeen);
    }

    [Fact]
    public async Task GetSalas_ReturnsDistinctSortedEventos()
    {
        using var ctx = CreateContext();
        ctx.ControlStatics.AddRange(
            Entry("a", new DateTime(2026, 1, 1), "Sala2"),
            Entry("b", new DateTime(2026, 1, 1), "Sala1"),
            Entry("c", new DateTime(2026, 1, 1), "Sala1"));
        await ctx.SaveChangesAsync();

        var salas = await new StatsService(ctx).GetSalasAsync();

        Assert.Equal(new[] { "Sala1", "Sala2" }, salas);
    }
}
