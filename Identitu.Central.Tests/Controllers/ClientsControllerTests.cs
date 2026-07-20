using Identitu.Central.Controllers;
using Identitu.Central.Data;
using Identitu.Central.DTOs;
using Identitu.Central.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

namespace Identitu.Central.Tests.Controllers;

public class ClientsControllerTests
{
    private static AppDbContext CreateContext() =>
        new(new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options);

    // The controller reads the acting sala from the JWT, so tests must supply a
    // principal or every write path throws before reaching the service.
    private static ClientsController Controller(AppDbContext ctx) =>
        new(new ClientService(ctx))
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(new ClaimsIdentity(new[] { new Claim("sala", "sala1") }))
                }
            }
        };

    private static CreateClientRequest NewClient(string sex = "", string nationality = "") => new()
    {
        Code = "00000000T",
        DocumentType = "DNI/NIF",
        Name = "JOSE",
        LastName = "FERNANDEZ",
        DateOfBirth = new DateOnly(1986, 3, 16),
        Sex = sex,
        Nationality = nationality
    };

    [Fact]
    public async Task Create_InvalidSex_Returns400()
    {
        using var ctx = CreateContext();
        var controller = Controller(ctx);

        var result = await controller.Create(NewClient(sex: "Z"));

        var bad = Assert.IsType<BadRequestObjectResult>(result);
        Assert.Equal("INVALID_VALUE", Assert.IsType<ErrorResponse>(bad.Value).Error);
    }

    [Fact]
    public async Task Update_InvalidNationality_Returns400()
    {
        using var ctx = CreateContext();
        var controller = Controller(ctx);
        await controller.Create(NewClient());

        var result = await controller.Update(
            "00000000T", new UpdateClientRequest { Nationality = "ESP" });

        var bad = Assert.IsType<BadRequestObjectResult>(result);
        Assert.Equal("INVALID_VALUE", Assert.IsType<ErrorResponse>(bad.Value).Error);
    }

    [Fact]
    public async Task Create_ValidDemographics_RoundTripsThroughTheApi()
    {
        using var ctx = CreateContext();
        var controller = Controller(ctx);

        var result = await controller.Create(NewClient("M", "ES"));

        var created = Assert.IsType<CreatedAtActionResult>(result);
        var dto = Assert.IsType<ClientDto>(created.Value);
        Assert.Equal("M", dto.Sex);
        Assert.Equal("ES", dto.Nationality);
    }
}
