using Identitu.Central.Data;
using Identitu.Central.Models;
using Identitu.Central.Services;
using Microsoft.EntityFrameworkCore;

namespace Identitu.Central.Tests.Services;

public class ClientServiceTests
{
    private static AppDbContext CreateContext() =>
        new(new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options);

    private static Client Cli(string code, string name, string lastName, DateTime? deleted = null) =>
        new() { Code = code, Name = name, LastName = lastName, Deleted = deleted ?? Client.NotDeletedSentinel };

    [Fact]
    public async Task Search_MatchesNameSurnameOrCode_CaseInsensitive()
    {
        using var ctx = CreateContext();
        ctx.Clients.AddRange(
            Cli("00000000T", "JOSE", "FERNANDEZ"),
            Cli("12345678Z", "MARIA", "LOPEZ"),
            Cli("99999999X", "PEDRO", "GARCIA"));
        await ctx.SaveChangesAsync();
        var svc = new ClientService(ctx);

        Assert.Equal("00000000T", Assert.Single(await svc.SearchAsync("fern")).Code);
        Assert.Equal("12345678Z", Assert.Single(await svc.SearchAsync("mar")).Code);
        Assert.Equal("00000000T", Assert.Single(await svc.SearchAsync("0000")).Code);
    }

    [Fact]
    public async Task Search_QuerySpanningNameAndSurname_Matches()
    {
        using var ctx = CreateContext();
        ctx.Clients.AddRange(
            Cli("00000000T", "JOSE", "FERNANDEZ"),
            Cli("12345678Z", "JOSE", "GARCIA"));
        await ctx.SaveChangesAsync();
        var svc = new ClientService(ctx);

        Assert.Equal("00000000T", Assert.Single(await svc.SearchAsync("jose fernandez")).Code);
        Assert.Equal("00000000T", Assert.Single(await svc.SearchAsync("fernandez jose")).Code);
    }

    [Fact]
    public async Task Search_ExcludesDeleted()
    {
        using var ctx = CreateContext();
        ctx.Clients.Add(Cli("00000000T", "JOSE", "FERNANDEZ", deleted: new DateTime(2026, 1, 1)));
        await ctx.SaveChangesAsync();

        Assert.Empty(await new ClientService(ctx).SearchAsync("jose"));
    }

    [Fact]
    public async Task Search_BlankQuery_ReturnsEmpty()
    {
        using var ctx = CreateContext();
        ctx.Clients.Add(Cli("00000000T", "JOSE", "FERNANDEZ"));
        await ctx.SaveChangesAsync();

        Assert.Empty(await new ClientService(ctx).SearchAsync("   "));
    }

    [Fact]
    public async Task Search_CapsResultsAt200()
    {
        using var ctx = CreateContext();
        for (int i = 0; i < 250; i++)
            ctx.Clients.Add(Cli($"C{i:000}", "TESTUSER", "X"));
        await ctx.SaveChangesAsync();

        Assert.Equal(200, (await new ClientService(ctx).SearchAsync("testuser")).Count);
    }
}
