using Identitu.Central.Data;
using Identitu.Central.Models;
using Microsoft.EntityFrameworkCore;

namespace Identitu.Central.Tests.Services;

public class SystemUserSchemaTests
{
    private static AppDbContext CreateContext() =>
        new(new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options);

    [Fact]
    public async Task PasswordHash_PersistsAndDefaultsToNull()
    {
        using var ctx = CreateContext();
        ctx.SystemUsers.Add(new SystemUser { Login = "admin", Rol = 1 });
        await ctx.SaveChangesAsync();

        var loaded = await ctx.SystemUsers.SingleAsync(u => u.Login == "admin");
        Assert.Null(loaded.PasswordHash);

        loaded.PasswordHash = "hash";
        await ctx.SaveChangesAsync();
        Assert.Equal("hash", (await ctx.SystemUsers.SingleAsync(u => u.Login == "admin")).PasswordHash);
    }
}
