using Identitu.Central.Data;
using Identitu.Central.DTOs;
using Identitu.Central.Services;
using Microsoft.EntityFrameworkCore;

namespace Identitu.Central.Tests.Services;

public class ClientServiceDemographicsTests
{
    private static AppDbContext CreateContext() =>
        new(new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options);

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
    public async Task Create_PersistsSexAndNationality()
    {
        using var ctx = CreateContext();

        var created = await new ClientService(ctx).CreateAsync(NewClient("M", "ES"), "sala1");

        Assert.Equal("M", created.Sex);
        Assert.Equal("ES", created.Nationality);
    }

    [Fact]
    public async Task Create_NormalizesToUppercase()
    {
        using var ctx = CreateContext();

        var created = await new ClientService(ctx).CreateAsync(NewClient("m", "es"), "sala1");

        Assert.Equal("M", created.Sex);
        Assert.Equal("ES", created.Nationality);
    }

    [Fact]
    public async Task Create_OmittedFields_DefaultToBlank()
    {
        using var ctx = CreateContext();

        var created = await new ClientService(ctx).CreateAsync(NewClient(), "sala1");

        Assert.Equal("", created.Sex);
        Assert.Equal("", created.Nationality);
    }

    [Theory]
    [InlineData("Z", "ES")]
    [InlineData("M", "ESP")]
    public async Task Create_InvalidValues_Throws(string sex, string nationality)
    {
        using var ctx = CreateContext();

        var ex = await Assert.ThrowsAsync<ServiceException>(() =>
            new ClientService(ctx).CreateAsync(NewClient(sex, nationality), "sala1"));

        Assert.Equal("INVALID_VALUE", ex.ErrorCode);
    }

    [Fact]
    public async Task Update_SetsSexAndNationality()
    {
        using var ctx = CreateContext();
        var svc = new ClientService(ctx);
        await svc.CreateAsync(NewClient(), "sala1");

        var updated = await svc.UpdateAsync(
            "00000000T", new UpdateClientRequest { Sex = "f", Nationality = "ro" }, "sala1");

        Assert.Equal("F", updated.Sex);
        Assert.Equal("RO", updated.Nationality);
    }

    // Every other field on UpdateClientRequest is patch-style: null leaves it alone.
    [Fact]
    public async Task Update_OmittedFields_LeaveExistingValuesIntact()
    {
        using var ctx = CreateContext();
        var svc = new ClientService(ctx);
        await svc.CreateAsync(NewClient("M", "ES"), "sala1");

        var updated = await svc.UpdateAsync(
            "00000000T", new UpdateClientRequest { Email = "jose@example.com" }, "sala1");

        Assert.Equal("M", updated.Sex);
        Assert.Equal("ES", updated.Nationality);
    }

    // Blank is the "unknown" value, so clearing a wrongly-entered field must be possible.
    [Fact]
    public async Task Update_BlankValue_ClearsField()
    {
        using var ctx = CreateContext();
        var svc = new ClientService(ctx);
        await svc.CreateAsync(NewClient("M", "ES"), "sala1");

        var updated = await svc.UpdateAsync(
            "00000000T", new UpdateClientRequest { Sex = "", Nationality = "" }, "sala1");

        Assert.Equal("", updated.Sex);
        Assert.Equal("", updated.Nationality);
    }

    [Fact]
    public async Task Update_InvalidSex_Throws()
    {
        using var ctx = CreateContext();
        var svc = new ClientService(ctx);
        await svc.CreateAsync(NewClient(), "sala1");

        var ex = await Assert.ThrowsAsync<ServiceException>(() =>
            svc.UpdateAsync("00000000T", new UpdateClientRequest { Sex = "Z" }, "sala1"));

        Assert.Equal("INVALID_VALUE", ex.ErrorCode);
    }
}
