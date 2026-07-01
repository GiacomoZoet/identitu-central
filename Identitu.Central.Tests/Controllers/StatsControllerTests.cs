using Identitu.Central.Controllers;
using Identitu.Central.Data;
using Identitu.Central.DTOs;
using Identitu.Central.Models;
using Identitu.Central.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Identitu.Central.Tests.Controllers;

public class StatsControllerTests
{
    private static AppDbContext CreateContext() =>
        new(new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options);

    [Fact]
    public async Task VisitorProfile_UnknownCode_Returns404()
    {
        using var ctx = CreateContext();
        var controller = new StatsController(new StatsService(ctx), new ClientService(ctx));

        var result = await controller.VisitorProfile("does-not-exist");

        var notFound = Assert.IsType<NotFoundObjectResult>(result);
        var error = Assert.IsType<ErrorResponse>(notFound.Value);
        Assert.Equal("NOT_FOUND", error.Error);
    }

    [Fact]
    public async Task VisitorProfile_RegisteredClient_PrefersClientIdentityOverEntryLogSpelling()
    {
        using var ctx = CreateContext();
        ctx.ControlStatics.Add(new ControlStatic
        {
            Code = "48406869B", Fecha = new DateTime(2026, 1, 1), Evento = "Sala1",
            Name = "JOSE", Surname = "FERNANDEZ"
        });
        ctx.Clients.Add(new Client
        {
            Code = "48406869B", Name = "José", LastName = "Fernández Torrent",
            DocumentType = "DNI/NIF", Email = "jose@example.com", Phone = "600123456",
            DateOfBirth = new DateOnly(1986, 3, 16), Deleted = Client.NotDeletedSentinel
        });
        await ctx.SaveChangesAsync();
        var controller = new StatsController(new StatsService(ctx), new ClientService(ctx));

        var result = await controller.VisitorProfile("48406869B");

        var ok = Assert.IsType<OkObjectResult>(result);
        var profile = Assert.IsType<VisitorProfileDto>(ok.Value);
        Assert.Equal("José", profile.Name);
        Assert.Equal("Fernández Torrent", profile.Surname);
        Assert.Equal("jose@example.com", profile.Email);
        Assert.Equal(new DateOnly(1986, 3, 16), profile.DateOfBirth);
    }

    [Fact]
    public async Task VisitorProfile_UnregisteredCode_FallsBackToEntryLogName()
    {
        using var ctx = CreateContext();
        ctx.ControlStatics.Add(new ControlStatic
        {
            Code = "99999999X", Fecha = new DateTime(2026, 1, 1), Evento = "Sala1", Name = "PEDRO", Surname = "GARCIA"
        });
        await ctx.SaveChangesAsync();
        var controller = new StatsController(new StatsService(ctx), new ClientService(ctx));

        var result = await controller.VisitorProfile("99999999X");

        var ok = Assert.IsType<OkObjectResult>(result);
        var profile = Assert.IsType<VisitorProfileDto>(ok.Value);
        Assert.Equal("PEDRO", profile.Name);
        Assert.Equal("GARCIA", profile.Surname);
        Assert.Null(profile.DateOfBirth);
        Assert.Equal("", profile.Email);
    }

    [Fact]
    public async Task VisitorEntries_ReturnsPaginatedPageForCode()
    {
        using var ctx = CreateContext();
        ctx.ControlStatics.Add(new ControlStatic
        {
            Code = "a", Fecha = new DateTime(2026, 1, 1), Evento = "Sala1", Name = "N", Surname = "S"
        });
        await ctx.SaveChangesAsync();
        var controller = new StatsController(new StatsService(ctx), new ClientService(ctx));

        var result = await controller.VisitorEntries("a", 1, 50);

        var ok = Assert.IsType<OkObjectResult>(result);
        var page = Assert.IsType<EntriesPage>(ok.Value);
        Assert.Equal(1, page.Total);
        Assert.Single(page.Items);
    }
}
