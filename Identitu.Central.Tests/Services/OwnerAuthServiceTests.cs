using Identitu.Central.Data;
using Identitu.Central.Models;
using Identitu.Central.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;

namespace Identitu.Central.Tests.Services;

public class OwnerAuthServiceTests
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

    private static IConfiguration Config() =>
        new ConfigurationBuilder().AddInMemoryCollection().Build();

    private static OwnerAuthService Service(AppDbContext ctx) =>
        new(ctx, JwtOptions(), Config());

    [Fact]
    public async Task Login_ValidOwner_ReturnsSuccessWithToken()
    {
        using var ctx = CreateContext();
        ctx.SystemUsers.Add(new SystemUser
        {
            Login = "admin", Rol = 1,
            Password = BCrypt.Net.BCrypt.HashPassword("pw")
        });
        await ctx.SaveChangesAsync();

        var result = await Service(ctx).LoginAsync("admin", "pw");

        Assert.Equal(OwnerLoginStatus.Success, result.Status);
        Assert.False(string.IsNullOrEmpty(result.Token));
    }

    [Fact]
    public async Task Login_WrongPassword_ReturnsInvalidCredentials()
    {
        using var ctx = CreateContext();
        ctx.SystemUsers.Add(new SystemUser
        {
            Login = "admin", Rol = 1,
            Password = BCrypt.Net.BCrypt.HashPassword("pw")
        });
        await ctx.SaveChangesAsync();

        var result = await Service(ctx).LoginAsync("admin", "nope");

        Assert.Equal(OwnerLoginStatus.InvalidCredentials, result.Status);
    }

    [Fact]
    public async Task Login_NonOwnerRol_ReturnsInvalidCredentials()
    {
        using var ctx = CreateContext();
        ctx.SystemUsers.Add(new SystemUser
        {
            Login = "caja", Rol = 2,
            Password = BCrypt.Net.BCrypt.HashPassword("pw")
        });
        await ctx.SaveChangesAsync();

        var result = await Service(ctx).LoginAsync("caja", "pw");

        Assert.Equal(OwnerLoginStatus.InvalidCredentials, result.Status);
    }

    [Fact]
    public async Task Login_LegacyPassword_ReturnsPasswordNotSet()
    {
        using var ctx = CreateContext();
        // Legacy non-bcrypt value (8-byte DES base64), as found in the real users table
        ctx.SystemUsers.Add(new SystemUser { Login = "admin", Rol = 1, Password = "snw0/KiciB0=" });
        await ctx.SaveChangesAsync();

        var result = await Service(ctx).LoginAsync("admin", "anything");

        Assert.Equal(OwnerLoginStatus.PasswordNotSet, result.Status);
    }

    [Fact]
    public async Task SetPassword_OverLegacy_SetsHashAndAllowsLogin()
    {
        using var ctx = CreateContext();
        ctx.SystemUsers.Add(new SystemUser { Login = "admin", Rol = 1, Password = "snw0/KiciB0=" });
        await ctx.SaveChangesAsync();

        var ok = await Service(ctx).SetPasswordAsync("admin", "newpw");
        Assert.True(ok);

        var login = await Service(ctx).LoginAsync("admin", "newpw");
        Assert.Equal(OwnerLoginStatus.Success, login.Status);
    }

    [Fact]
    public async Task SetPassword_WhenAlreadySet_ReturnsFalse()
    {
        using var ctx = CreateContext();
        ctx.SystemUsers.Add(new SystemUser
        {
            Login = "admin", Rol = 1,
            Password = BCrypt.Net.BCrypt.HashPassword("pw")
        });
        await ctx.SaveChangesAsync();

        var ok = await Service(ctx).SetPasswordAsync("admin", "newpw");
        Assert.False(ok);
    }
}
