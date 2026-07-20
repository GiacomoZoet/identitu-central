using Identitu.Central.Models;
using Microsoft.EntityFrameworkCore;

namespace Identitu.Central.Data;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    public DbSet<Persona> Personas => Set<Persona>();
    public DbSet<Entrada> Entradas => Set<Entrada>();
    public DbSet<Cambio> Cambios => Set<Cambio>();

    // MySQL tables mapped via [Table]/[Column] attributes on the models, never
    // created or altered by EF. Schema changes ship as SQL in db/.
    public DbSet<SalaCredential> SalaCredentials => Set<SalaCredential>();
    public DbSet<Client> Clients => Set<Client>();
    public DbSet<ControlStatic> ControlStatics => Set<ControlStatic>();
    public DbSet<SystemUser> SystemUsers => Set<SystemUser>();
    public DbSet<FingerSp> FingersSp => Set<FingerSp>();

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
