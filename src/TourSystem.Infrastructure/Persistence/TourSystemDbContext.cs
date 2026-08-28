using Microsoft.EntityFrameworkCore;
using TourSystem.Domain.Entities;

namespace TourSystem.Infrastructure.Persistence;

/// <summary>
/// Il contesto EF Core. Non possiede lo schema: lo schema è
/// <c>db/schema.sql</c> (ADR-016) e questo contesto lo rispecchia. Per questo
/// non esistono migrazioni EF — e un test di integrazione confronta il modello
/// con il database reale.
/// </summary>
public sealed class TourSystemDbContext(DbContextOptions<TourSystemDbContext> options)
    : DbContext(options)
{
    public DbSet<Division> Divisions => Set<Division>();
    public DbSet<AppUser> Users => Set<AppUser>();
    public DbSet<UserRole> UserRoles => Set<UserRole>();
    public DbSet<StaffPosition> StaffPositions => Set<StaffPosition>();
    public DbSet<AuditEntry> AuditEntries => Set<AuditEntry>();
    public DbSet<Airport> Airports => Set<Airport>();
    public DbSet<Runway> Runways => Set<Runway>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(TourSystemDbContext).Assembly);
    }
}
