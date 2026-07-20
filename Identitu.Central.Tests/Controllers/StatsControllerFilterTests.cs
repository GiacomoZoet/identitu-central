using Identitu.Central.Controllers;
using Identitu.Central.Data;
using Identitu.Central.DTOs;
using Identitu.Central.Models;
using Identitu.Central.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Identitu.Central.Tests.Controllers;

public class StatsControllerFilterTests
{
    private static AppDbContext CreateContext() =>
        new(new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options);

    private static StatsController Controller(AppDbContext ctx) =>
        new(new StatsService(ctx), new ClientService(ctx));

    private static readonly DateTime From = new(2026, 1, 1);
    private static readonly DateTime To = new(2026, 1, 31);

    private static async Task<AppDbContext> Seeded()
    {
        var ctx = CreateContext();
        ctx.Clients.Add(new Client
        {
            Code = "man-es", Name = "N", LastName = "S", Sex = "M", Nationality = "ES",
            Deleted = Client.NotDeletedSentinel
        });
        ctx.ControlStatics.Add(new ControlStatic
        {
            Code = "man-es", Fecha = new DateTime(2026, 1, 2), Sala = "Sala1",
            Name = "N", Surname = "S"
        });
        await ctx.SaveChangesAsync();
        return ctx;
    }

    private static ErrorResponse BadRequestError(IActionResult result)
    {
        var bad = Assert.IsType<BadRequestObjectResult>(result);
        return Assert.IsType<ErrorResponse>(bad.Value);
    }

    [Theory]
    [InlineData("Z")]
    [InlineData("male")]
    [InlineData("1")]
    public async Task Entries_InvalidSex_Returns400(string sex)
    {
        using var ctx = await Seeded();

        var result = await Controller(ctx).Entries(From, To, null, 1, 50, sex, null);

        Assert.Equal("INVALID_FILTER", BadRequestError(result).Error);
    }

    [Theory]
    [InlineData("E")]
    [InlineData("ESP")]
    [InlineData("E1")]
    public async Task Entries_InvalidNationality_Returns400(string nationality)
    {
        using var ctx = await Seeded();

        var result = await Controller(ctx).Entries(From, To, null, 1, 50, null, nationality);

        Assert.Equal("INVALID_FILTER", BadRequestError(result).Error);
    }

    [Fact]
    public async Task Visitors_InvalidSex_Returns400()
    {
        using var ctx = await Seeded();

        var result = await Controller(ctx).Visitors(From, To, null, null, "Z", null);

        Assert.Equal("INVALID_FILTER", BadRequestError(result).Error);
    }

    [Fact]
    public async Task Overview_InvalidNationality_Returns400()
    {
        using var ctx = await Seeded();

        var result = await Controller(ctx).Overview(12, null, null, "ESP");

        Assert.Equal("INVALID_FILTER", BadRequestError(result).Error);
    }

    // The dashboard sends lowercase codes from its select options; they must match
    // the uppercase values stored on the client record.
    [Fact]
    public async Task Entries_LowercaseFilters_AreNormalizedAndMatch()
    {
        using var ctx = await Seeded();

        var result = await Controller(ctx).Entries(From, To, null, 1, 50, "m", "es");

        var page = Assert.IsType<EntriesPage>(Assert.IsType<OkObjectResult>(result).Value);
        Assert.Equal(1, page.Total);
    }

    // "Todas" options submit an empty value; that means "no filter", not "match blanks".
    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task Entries_BlankFilters_AreTreatedAsAbsent(string blank)
    {
        using var ctx = await Seeded();

        var result = await Controller(ctx).Entries(From, To, null, 1, 50, blank, blank);

        var page = Assert.IsType<EntriesPage>(Assert.IsType<OkObjectResult>(result).Value);
        Assert.Equal(1, page.Total);
    }

    [Fact]
    public async Task Nationalities_ReturnsCodesInUse()
    {
        using var ctx = await Seeded();

        var result = await Controller(ctx).Nationalities();

        var codes = Assert.IsType<List<string>>(Assert.IsType<OkObjectResult>(result).Value);
        Assert.Equal("ES", Assert.Single(codes));
    }
}
