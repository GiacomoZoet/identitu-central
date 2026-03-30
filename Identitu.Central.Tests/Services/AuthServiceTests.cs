using Identitu.Central.Data;
using Identitu.Central.Models;
using Identitu.Central.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Identitu.Central.Tests.Services;

public class AuthServiceTests
{
    private static AppDbContext CreateContext() =>
        new(new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options);

    private static IOptions<JwtConfig> JwtOptions() =>
        Options.Create(new JwtConfig
        {
            Secret = "test-secret-key-must-be-at-least-32-characters!",
            Issuer = "IdentituServer",
            Audience = "IdentituSalas"
        });

    [Fact]
    public async Task ValidKey_ReturnsNonNullToken()
    {
        using var ctx = CreateContext();
        ctx.SalaCredentials.Add(new SalaCredential
        {
            SalaId = "Sala1",
            ApiKeyHash = BCrypt.Net.BCrypt.HashPassword("secret"),
            Activo = true
        });
        await ctx.SaveChangesAsync();

        var service = new AuthService(ctx, JwtOptions());
        var token = await service.ValidateAndGenerateTokenAsync("secret", "Sala1");

        Assert.NotNull(token);
    }

    [Fact]
    public async Task WrongKey_ReturnsNull()
    {
        using var ctx = CreateContext();
        ctx.SalaCredentials.Add(new SalaCredential
        {
            SalaId = "Sala1",
            ApiKeyHash = BCrypt.Net.BCrypt.HashPassword("secret"),
            Activo = true
        });
        await ctx.SaveChangesAsync();

        var service = new AuthService(ctx, JwtOptions());
        var token = await service.ValidateAndGenerateTokenAsync("wrong-key", "Sala1");

        Assert.Null(token);
    }

    [Fact]
    public async Task InactiveSala_ReturnsNull()
    {
        using var ctx = CreateContext();
        ctx.SalaCredentials.Add(new SalaCredential
        {
            SalaId = "Sala2",
            ApiKeyHash = BCrypt.Net.BCrypt.HashPassword("key2"),
            Activo = false
        });
        await ctx.SaveChangesAsync();

        var service = new AuthService(ctx, JwtOptions());
        var token = await service.ValidateAndGenerateTokenAsync("key2", "Sala2");

        Assert.Null(token);
    }

    [Fact]
    public async Task UnknownSalaId_ReturnsNull()
    {
        using var ctx = CreateContext();

        var service = new AuthService(ctx, JwtOptions());
        var token = await service.ValidateAndGenerateTokenAsync("anykey", "NonExistent");

        Assert.Null(token);
    }
}
