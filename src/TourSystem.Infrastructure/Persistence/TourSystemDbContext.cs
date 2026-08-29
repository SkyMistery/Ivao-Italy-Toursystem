using Microsoft.EntityFrameworkCore;
using TourSystem.Domain.Entities;
using TourSystem.Domain.Entities.Authoring;
using TourSystem.Domain.Entities.Pireps;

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

    // ─── Authoring (F1) ──────────────────────────────────────────────────────
    public DbSet<Season> Seasons => Set<Season>();
    public DbSet<TourCategory> TourCategories => Set<TourCategory>();
    public DbSet<Ruleset> Rulesets => Set<Ruleset>();
    public DbSet<RulesetVersion> RulesetVersions => Set<RulesetVersion>();
    public DbSet<Tour> Tours => Set<Tour>();
    public DbSet<TourTranslation> TourTranslations => Set<TourTranslation>();
    public DbSet<TourHub> TourHubs => Set<TourHub>();
    public DbSet<TourDefaultFleet> TourDefaultFleets => Set<TourDefaultFleet>();
    public DbSet<TourCallsignRule> TourCallsignRules => Set<TourCallsignRule>();
    public DbSet<Rotation> Rotations => Set<Rotation>();
    public DbSet<Leg> Legs => Set<Leg>();
    public DbSet<LegAircraft> LegAircraft => Set<LegAircraft>();
    public DbSet<LegCallsignRule> LegCallsignRules => Set<LegCallsignRule>();
    public DbSet<LegRule> LegRules => Set<LegRule>();
    public DbSet<LegManoeuvre> LegManoeuvres => Set<LegManoeuvre>();
    public DbSet<LegAmendment> LegAmendments => Set<LegAmendment>();

    // ─── PIREP (F2) ──────────────────────────────────────────────────────────
    public DbSet<Pirep> Pireps => Set<Pirep>();
    public DbSet<PirepTransition> PirepTransitions => Set<PirepTransition>();
    public DbSet<ReasonCode> ReasonCodes => Set<ReasonCode>();
    public DbSet<PilotRecord> PilotRecords => Set<PilotRecord>();
    public DbSet<PilotRecordReason> PilotRecordReasons => Set<PilotRecordReason>();


    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(TourSystemDbContext).Assembly);
    }
}
