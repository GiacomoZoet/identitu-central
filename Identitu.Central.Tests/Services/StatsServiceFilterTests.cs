using Identitu.Central.Data;
using Identitu.Central.Models;
using Identitu.Central.Services;
using Microsoft.EntityFrameworkCore;

namespace Identitu.Central.Tests.Services;

public class StatsServiceFilterTests
{
    private static AppDbContext CreateContext() =>
        new(new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options);

    private static ControlStatic Entry(string code, DateTime fecha, string sala = "Sala1") =>
        new() { Code = code, Fecha = fecha, Sala = sala, Name = "N", Surname = "S" };

    private static Client Cli(string code, string sex, string nationality, DateTime? deleted = null) =>
        new()
        {
            Code = code,
            Name = "N",
            LastName = "S",
            Sex = sex,
            Nationality = nationality,
            Deleted = deleted ?? Client.NotDeletedSentinel
        };

    private static readonly DateTime From = new(2026, 1, 1);
    private static readonly DateTime To = new(2026, 1, 31);

    // Two men (one Spanish, one Romanian), one woman (Spanish), and one visitor
    // with no client record at all — the common shape of this data.
    private static async Task<AppDbContext> Seeded()
    {
        var ctx = CreateContext();
        ctx.Clients.AddRange(
            Cli("man-es", "M", "ES"),
            Cli("man-ro", "M", "RO"),
            Cli("woman-es", "F", "ES"));
        ctx.ControlStatics.AddRange(
            Entry("man-es", new DateTime(2026, 1, 2)),
            Entry("man-ro", new DateTime(2026, 1, 3)),
            Entry("woman-es", new DateTime(2026, 1, 4)),
            Entry("no-client", new DateTime(2026, 1, 5)));
        await ctx.SaveChangesAsync();
        return ctx;
    }

    [Fact]
    public async Task GetEntries_FiltersBySex()
    {
        using var ctx = await Seeded();

        var page = await new StatsService(ctx).GetEntriesAsync(From, To, null, 1, 50, "M", null);

        Assert.Equal(2, page.Total);
        Assert.All(page.Items, i => Assert.Contains("man", i.Code));
    }

    [Fact]
    public async Task GetEntries_FiltersByNationality()
    {
        using var ctx = await Seeded();

        var page = await new StatsService(ctx).GetEntriesAsync(From, To, null, 1, 50, null, "ES");

        Assert.Equal(2, page.Total);
        Assert.All(page.Items, i => Assert.EndsWith("-es", i.Code));
    }

    [Fact]
    public async Task GetEntries_CombinesSexAndNationality()
    {
        using var ctx = await Seeded();

        var page = await new StatsService(ctx).GetEntriesAsync(From, To, null, 1, 50, "M", "ES");

        Assert.Equal("man-es", Assert.Single(page.Items).Code);
    }

    [Fact]
    public async Task GetEntries_CombinesWithSala()
    {
        using var ctx = await Seeded();
        ctx.ControlStatics.Add(Entry("man-es", new DateTime(2026, 1, 6), "Sala2"));
        await ctx.SaveChangesAsync();

        var page = await new StatsService(ctx).GetEntriesAsync(From, To, "Sala2", 1, 50, "M", null);

        Assert.Equal("Sala2", Assert.Single(page.Items).Sala);
    }

    // Filtering on a person attribute can only include people we hold that
    // attribute for, so scan-only visitors drop out rather than leaking through.
    [Fact]
    public async Task GetEntries_FilteringExcludesVisitorsWithNoClientRecord()
    {
        using var ctx = await Seeded();

        var page = await new StatsService(ctx).GetEntriesAsync(From, To, null, 1, 50, "M", null);

        Assert.DoesNotContain(page.Items, i => i.Code == "no-client");
    }

    [Fact]
    public async Task GetEntries_NoFilters_ReturnsEveryoneIncludingScanOnlyVisitors()
    {
        using var ctx = await Seeded();

        var page = await new StatsService(ctx).GetEntriesAsync(From, To, null, 1, 50, null, null);

        Assert.Equal(4, page.Total);
        Assert.Contains(page.Items, i => i.Code == "no-client");
    }

    [Fact]
    public async Task GetEntries_SoftDeletedClientsNeverMatch()
    {
        using var ctx = CreateContext();
        ctx.Clients.Add(Cli("gone", "M", "ES", deleted: new DateTime(2026, 1, 1)));
        ctx.ControlStatics.Add(Entry("gone", new DateTime(2026, 1, 2)));
        await ctx.SaveChangesAsync();

        var page = await new StatsService(ctx).GetEntriesAsync(From, To, null, 1, 50, "M", null);

        Assert.Equal(0, page.Total);
    }

    [Fact]
    public async Task GetVisitors_FiltersBySexAndNationality()
    {
        using var ctx = await Seeded();

        var visitors = await new StatsService(ctx).GetVisitorsAsync(From, To, null, null, "M", "RO");

        Assert.Equal("man-ro", Assert.Single(visitors).Code);
    }

    [Fact]
    public async Task GetOverview_FiltersByNationality()
    {
        using var ctx = await Seeded();

        var overview = await new StatsService(ctx).GetOverviewAsync(
            12, null, new DateTime(2026, 1, 31), null, "ES");

        Assert.Equal(2, overview.Totals.Sum());
    }

    [Fact]
    public async Task GetNationalities_ReturnsDistinctNonEmptyCodesSorted()
    {
        using var ctx = await Seeded();
        ctx.Clients.Add(Cli("blank", "", ""));
        await ctx.SaveChangesAsync();

        var codes = await new StatsService(ctx).GetNationalitiesAsync();

        Assert.Equal(new[] { "ES", "RO" }, codes);
    }

    [Fact]
    public async Task GetNationalities_ExcludesSoftDeletedClients()
    {
        using var ctx = await Seeded();
        ctx.Clients.Add(Cli("gone", "M", "MA", deleted: new DateTime(2026, 1, 1)));
        await ctx.SaveChangesAsync();

        var codes = await new StatsService(ctx).GetNationalitiesAsync();

        Assert.DoesNotContain("MA", codes);
    }
}
