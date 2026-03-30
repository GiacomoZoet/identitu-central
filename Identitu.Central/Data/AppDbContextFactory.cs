// Identitu.Central/Data/AppDbContextFactory.cs
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Identitu.Central.Data;

/// <summary>
/// Design-time factory for EF Core migrations tooling only.
/// Set IDENTITU_DESIGN_CS env var before running migrations.
/// </summary>
public class AppDbContextFactory : IDesignTimeDbContextFactory<AppDbContext>
{
    public AppDbContext CreateDbContext(string[] args)
    {
        var connectionString = Environment.GetEnvironmentVariable("IDENTITU_DESIGN_CS")
            ?? "Server=localhost;Database=identitu_design;User=root;Password=root;";

        var optionsBuilder = new DbContextOptionsBuilder<AppDbContext>();
        optionsBuilder.UseMySql(connectionString, ServerVersion.Parse("8.0.0-mysql"));
        return new AppDbContext(optionsBuilder.Options);
    }
}
