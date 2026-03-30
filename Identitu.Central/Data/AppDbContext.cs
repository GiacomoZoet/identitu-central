using Identitu.Central.Models;
using Microsoft.EntityFrameworkCore;

namespace Identitu.Central.Data;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    public DbSet<Persona> Personas => Set<Persona>();
    public DbSet<Entrada> Entradas => Set<Entrada>();
    public DbSet<Cambio> Cambios => Set<Cambio>();
    public DbSet<SalaCredential> SalaCredentials => Set<SalaCredential>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // Persona: unique index on NumeroDocumento, regular index on HuellaHash
        modelBuilder.Entity<Persona>(e =>
        {
            e.HasIndex(p => p.NumeroDocumento).IsUnique();
            e.HasIndex(p => p.HuellaHash);
        });

        // Cambio: index on FechaCambio — piggyback sync queries filter heavily on this
        modelBuilder.Entity<Cambio>(e =>
        {
            e.HasIndex(c => c.FechaCambio);
        });

        // SalaCredential: string PK (no auto-increment)
        modelBuilder.Entity<SalaCredential>(e =>
        {
            e.HasKey(s => s.SalaId);
        });
    }
}
