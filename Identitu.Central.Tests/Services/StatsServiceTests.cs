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
        new() { Code = code, Fecha = fecha, Sala = sala, Name = name, Surname = surname };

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
    public async Task GetVisitors_UsesMostFrequentNameVariant_NotAlphabeticalMax()
    {
        using var ctx = CreateContext();
        // Noisy scanner data: 3 correct scans + 1 garbled scan missing the first
        // letter of both name and surname. Alphabetical Max would surface the
        // garbled "UIS UIZ TAYLOR"; the correct name is the frequent variant.
        ctx.ControlStatics.AddRange(
            Entry("X1", new DateTime(2026, 1, 1), "Sala1", name: "LUIS", surname: "RUIZ TAYLOR"),
            Entry("X1", new DateTime(2026, 1, 2), "Sala1", name: "LUIS", surname: "RUIZ TAYLOR"),
            Entry("X1", new DateTime(2026, 1, 3), "Sala1", name: "LUIS", surname: "RUIZ TAYLOR"),
            Entry("X1", new DateTime(2026, 1, 4), "Sala1", name: "UIS", surname: "UIZ TAYLOR"));
        await ctx.SaveChangesAsync();

        var v = Assert.Single(await new StatsService(ctx).GetVisitorsAsync(
            new DateTime(2026, 1, 1), new DateTime(2026, 1, 31), null));

        Assert.Equal("LUIS", v.Name);
        Assert.Equal("RUIZ TAYLOR", v.Surname);
        Assert.Equal(4, v.EntryCount); // every scan still counts
        Assert.Equal(new DateTime(2026, 1, 1), v.FirstSeen);
        Assert.Equal(new DateTime(2026, 1, 4), v.LastSeen);
    }

    [Fact]
    public async Task GetVisitors_FiltersByQuery_MatchesNameSurnameOrCode_CaseInsensitive()
    {
        using var ctx = CreateContext();
        ctx.ControlStatics.AddRange(
            Entry("00000000T", new DateTime(2026, 1, 1), "Sala1", name: "JOSE", surname: "FERNANDEZ"),
            Entry("12345678Z", new DateTime(2026, 1, 2), "Sala1", name: "MARIA", surname: "LOPEZ"),
            Entry("99999999X", new DateTime(2026, 1, 3), "Sala1", name: "PEDRO", surname: "GARCIA"));
        await ctx.SaveChangesAsync();
        var svc = new StatsService(ctx);
        var from = new DateTime(2026, 1, 1);
        var to = new DateTime(2026, 1, 31);

        var bySurname = await svc.GetVisitorsAsync(from, to, null, "fern");
        Assert.Equal("00000000T", Assert.Single(bySurname).Code);

        var byName = await svc.GetVisitorsAsync(from, to, null, "mar");
        Assert.Equal("12345678Z", Assert.Single(byName).Code);

        var byCode = await svc.GetVisitorsAsync(from, to, null, "0000");
        Assert.Equal("00000000T", Assert.Single(byCode).Code);
    }

    [Fact]
    public async Task GetVisitors_QuerySpanningNameAndSurname_Matches()
    {
        using var ctx = CreateContext();
        ctx.ControlStatics.AddRange(
            Entry("00000000T", new DateTime(2026, 1, 1), "Sala1", name: "JOSE", surname: "FERNANDEZ"),
            Entry("12345678Z", new DateTime(2026, 1, 2), "Sala1", name: "JOSE", surname: "GARCIA"));
        await ctx.SaveChangesAsync();
        var svc = new StatsService(ctx);
        var from = new DateTime(2026, 1, 1);
        var to = new DateTime(2026, 1, 31);

        var match = await svc.GetVisitorsAsync(from, to, null, "jose fernandez");
        Assert.Equal("00000000T", Assert.Single(match).Code);

        // order within the query shouldn't matter
        var reversed = await svc.GetVisitorsAsync(from, to, null, "fernandez jose");
        Assert.Equal("00000000T", Assert.Single(reversed).Code);
    }

    [Fact]
    public async Task GetVisitors_WithQuery_IgnoresDateRange()
    {
        using var ctx = CreateContext();
        // Visitor's only activity is outside the requested range.
        ctx.ControlStatics.Add(
            Entry("00000000T", new DateTime(2025, 6, 1), "Sala1", name: "JOSE", surname: "FERNANDEZ"));
        await ctx.SaveChangesAsync();

        var match = await new StatsService(ctx).GetVisitorsAsync(
            new DateTime(2026, 1, 1), new DateTime(2026, 1, 31), null, "fern");

        Assert.Equal("00000000T", Assert.Single(match).Code);
    }

    [Fact]
    public async Task GetVisitors_BlankQuery_StillFiltersByDateRange()
    {
        using var ctx = CreateContext();
        ctx.ControlStatics.AddRange(
            Entry("a", new DateTime(2026, 1, 5), "Sala1"),
            Entry("b", new DateTime(2025, 6, 1), "Sala1")); // outside range
        await ctx.SaveChangesAsync();

        var inRange = await new StatsService(ctx).GetVisitorsAsync(
            new DateTime(2026, 1, 1), new DateTime(2026, 1, 31), null);

        Assert.Equal("a", Assert.Single(inRange).Code);
    }

    [Fact]
    public async Task GetVisitors_BlankQuery_ReturnsAll()
    {
        using var ctx = CreateContext();
        ctx.ControlStatics.AddRange(
            Entry("a", new DateTime(2026, 1, 1), "Sala1", name: "JOSE"),
            Entry("b", new DateTime(2026, 1, 2), "Sala1", name: "MARIA"));
        await ctx.SaveChangesAsync();

        var all = await new StatsService(ctx).GetVisitorsAsync(
            new DateTime(2026, 1, 1), new DateTime(2026, 1, 31), null, "  ");

        Assert.Equal(2, all.Count);
    }

    [Fact]
    public async Task GetSalas_ReturnsDistinctSortedSalas()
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

    [Fact]
    public async Task GetSalas_ExcludesBlankSalaFromRowsPredatingMultiSala()
    {
        using var ctx = CreateContext();
        ctx.ControlStatics.AddRange(
            Entry("a", new DateTime(2026, 1, 1), "Sala1"),
            Entry("b", new DateTime(2026, 1, 1), ""));
        await ctx.SaveChangesAsync();

        var salas = await new StatsService(ctx).GetSalasAsync();

        Assert.Equal(new[] { "Sala1" }, salas);
    }

    [Fact]
    public async Task GetVisitorProfile_AggregatesTotalsAndBySala()
    {
        using var ctx = CreateContext();
        ctx.ControlStatics.AddRange(
            Entry("a", new DateTime(2026, 1, 1, 9, 0, 0), "Sala1"),
            Entry("a", new DateTime(2026, 1, 2, 9, 0, 0), "Sala1"),
            Entry("a", new DateTime(2026, 1, 3, 9, 0, 0), "Sala2"));
        await ctx.SaveChangesAsync();

        var profile = await new StatsService(ctx).GetVisitorProfileAsync("a");

        Assert.NotNull(profile);
        Assert.Equal(3, profile!.TotalEntries);
        Assert.Equal(new DateTime(2026, 1, 1, 9, 0, 0), profile.FirstSeen);
        Assert.Equal(new DateTime(2026, 1, 3, 9, 0, 0), profile.LastSeen);
        Assert.Equal(2, profile.BySala.Count);
        Assert.Equal("Sala1", profile.BySala[0].Sala); // higher count first
        Assert.Equal(2, profile.BySala[0].Count);
        Assert.Equal("Sala2", profile.BySala[1].Sala);
        Assert.Equal(1, profile.BySala[1].Count);
    }

    [Fact]
    public async Task GetVisitorProfile_BySala_TiedCountsBreakAlphabetically()
    {
        using var ctx = CreateContext();
        ctx.ControlStatics.AddRange(
            Entry("a", new DateTime(2026, 1, 1), "Zeta"),
            Entry("a", new DateTime(2026, 1, 2), "Alpha"));
        await ctx.SaveChangesAsync();

        var profile = await new StatsService(ctx).GetVisitorProfileAsync("a");

        Assert.Equal(2, profile!.BySala.Count);
        Assert.Equal("Alpha", profile.BySala[0].Sala); // tied at count=1, alphabetical wins
        Assert.Equal("Zeta", profile.BySala[1].Sala);
    }

    [Fact]
    public async Task GetVisitorProfile_UnknownCode_ReturnsNull()
    {
        using var ctx = CreateContext();
        ctx.ControlStatics.Add(Entry("a", new DateTime(2026, 1, 1), "Sala1"));
        await ctx.SaveChangesAsync();

        var profile = await new StatsService(ctx).GetVisitorProfileAsync("does-not-exist");

        Assert.Null(profile);
    }

    [Fact]
    public async Task GetVisitorProfile_UsesMostFrequentNameVariant()
    {
        using var ctx = CreateContext();
        ctx.ControlStatics.AddRange(
            Entry("X1", new DateTime(2026, 1, 1), "Sala1", name: "LUIS", surname: "RUIZ TAYLOR"),
            Entry("X1", new DateTime(2026, 1, 2), "Sala1", name: "LUIS", surname: "RUIZ TAYLOR"),
            Entry("X1", new DateTime(2026, 1, 3), "Sala1", name: "UIS", surname: "UIZ TAYLOR"));
        await ctx.SaveChangesAsync();

        var profile = await new StatsService(ctx).GetVisitorProfileAsync("X1");

        Assert.Equal("LUIS", profile!.Name);
        Assert.Equal("RUIZ TAYLOR", profile.Surname);
    }

    [Fact]
    public async Task GetEntriesByCode_FiltersByCodeOnlyAndOrdersNewestFirst()
    {
        using var ctx = CreateContext();
        ctx.ControlStatics.AddRange(
            Entry("a", new DateTime(2026, 1, 1), "Sala1"),
            Entry("b", new DateTime(2026, 1, 2), "Sala1"),
            Entry("a", new DateTime(2026, 1, 3), "Sala2"));
        await ctx.SaveChangesAsync();

        var page = await new StatsService(ctx).GetEntriesByCodeAsync("a", 1, 50);

        Assert.Equal(2, page.Total);
        Assert.Equal(2, page.Items.Count);
        Assert.Equal("Sala2", page.Items[0].Sala); // newest first
        Assert.Equal("Sala1", page.Items[1].Sala);
    }

    [Fact]
    public async Task GetEntriesByCode_Paginates()
    {
        using var ctx = CreateContext();
        for (int i = 0; i < 5; i++)
            ctx.ControlStatics.Add(Entry("a", new DateTime(2026, 1, 1).AddMinutes(i), "Sala1"));
        await ctx.SaveChangesAsync();

        var page2 = await new StatsService(ctx).GetEntriesByCodeAsync("a", 2, 2);

        Assert.Equal(5, page2.Total);
        Assert.Equal(2, page2.Page);
        Assert.Equal(2, page2.Items.Count);
    }
}
