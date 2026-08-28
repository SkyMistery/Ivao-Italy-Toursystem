using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TourSystem.Application.Auditing;
using TourSystem.Application.Authorization;
using TourSystem.Application.Identity;
using TourSystem.Domain.Entities;
using TourSystem.Infrastructure;
using TourSystem.Infrastructure.Persistence;

namespace TourSystem.IntegrationTests.Identity;

/// <summary>
/// La riconciliazione dei ruoli su MariaDB vera. Il caso che conta è il terzo:
/// chi perde la carica perde il ruolo da solo, e il ruolo dato a mano resta.
/// Richiede il database di sviluppo: <c>docker compose up -d</c>.
/// </summary>
public sealed class LoginProvisionerTests
{
    private const int Vid = 999123;

    /// <summary>xUnit 2.x non ha un token di test: qui non serve annullare nulla.</summary>
    private static readonly CancellationToken Ct = CancellationToken.None;

    private static readonly DivisionOptions Divisione = new()
    {
        Code = "ZZ",
        Name = "Divisione di prova",
        Timezone = "Europe/Rome",
        RoleMapping =
        [
            new RoleMappingRule { Match = ["ZZ-DIR"], Role = TourSystemRoles.DivisionAdmin },
            new RoleMappingRule { MatchPattern = @"^ZZ-FOA\d+$", Role = TourSystemRoles.TourManager },
            new RoleMappingRule { EligibleForManualGrant = "^ZZ-.+$", Role = TourSystemRoles.Validator },
        ],
    };

    private static ServiceProvider BuildServices() =>
        new ServiceCollection()
            .AddLogging()
            .AddTourSystemPersistence(
                Environment.GetEnvironmentVariable("TOURSYSTEM_TEST_DB")
                ?? "Server=localhost;Port=3307;Database=toursystem;User Id=root;Password=dev",
                Divisione)
            .BuildServiceProvider();

    [Fact]
    public async Task IlPrimoLoginCreaUtente_carichEeRuoliDerivati()
    {
        await using var services = BuildServices();
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<TourSystemDbContext>();
        var provisioner = scope.ServiceProvider.GetRequiredService<ILoginProvisioner>();

        await using var tx = await db.Database.BeginTransactionAsync();
        var divisionId = await SeedDivisionAsync(db);

        var esito = await provisioner.ProvisionAsync(
            new LoginIdentity(Vid, "Mario", "Rossi", "m@example.org", "ZZ", ["ZZ-FOA3"]),
            Ct);

        Assert.Contains(TourSystemRoles.TourManager, esito.Roles);
        Assert.Contains(TourSystemRoles.Validator, esito.Roles);   // implicito, non una riga

        var righe = await db.UserRoles
            .Where(r => r.Vid == Vid && r.RevokedAt == null).ToListAsync(Ct);
        Assert.Single(righe);
        Assert.Equal(TourSystemRoles.TourManager, righe[0].Role);
        Assert.Equal(UserRoleSources.StaffPosition, righe[0].Source);

        var cariche = await db.StaffPositions
            .Where(p => p.Vid == Vid).ToListAsync(Ct);
        Assert.Equal("ZZ-FOA3", Assert.Single(cariche).PositionCode);

        var utente = await db.Users.SingleAsync(u => u.Vid == Vid, Ct);
        Assert.Equal(divisionId, utente.DivisionId);

        await tx.RollbackAsync(Ct);
    }

    [Fact]
    public async Task ChiLasciaLaCaricaPerdeIlRuolo_maQuelloDatoAManoResta()
    {
        await using var services = BuildServices();
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<TourSystemDbContext>();
        var provisioner = scope.ServiceProvider.GetRequiredService<ILoginProvisioner>();

        await using var tx = await db.Database.BeginTransactionAsync();
        var divisionId = await SeedDivisionAsync(db);

        await provisioner.ProvisionAsync(
            new LoginIdentity(Vid, "Mario", "Rossi", null, "ZZ", ["ZZ-FOA3"]),
            Ct);

        // Il validatore si nomina a mano: è l'unico modo, ed è ciò che non deve sparire.
        db.UserRoles.Add(new UserRole
        {
            Vid = Vid,
            DivisionId = divisionId,
            Role = TourSystemRoles.Validator,
            Source = UserRoleSources.Manual,
            Reason = "nominato dal direttore",
            GrantedAt = DateTime.UtcNow,
        });
        await db.SaveChangesAsync(Ct);

        // Secondo login: non è più nel FOD.
        var esito = await provisioner.ProvisionAsync(
            new LoginIdentity(Vid, "Mario", "Rossi", null, "ZZ", ["ZZ-AOA1"]),
            Ct);

        Assert.DoesNotContain(TourSystemRoles.TourManager, esito.Roles);
        Assert.Contains(TourSystemRoles.Validator, esito.Roles);

        var attivi = await db.UserRoles
            .Where(r => r.Vid == Vid && r.RevokedAt == null)
            .ToListAsync(Ct);
        Assert.Equal(UserRoleSources.Manual, Assert.Single(attivi).Source);

        var revocato = await db.UserRoles
            .SingleAsync(r => r.Vid == Vid && r.Role == TourSystemRoles.TourManager,
                Ct);
        Assert.NotNull(revocato.RevokedAt);
        Assert.Null(revocato.ActiveKey);   // la colonna generata lo lascia libero

        var cariche = await db.StaffPositions
            .Where(p => p.Vid == Vid).ToListAsync(Ct);
        Assert.Equal("ZZ-AOA1", Assert.Single(cariche).PositionCode);

        await tx.RollbackAsync(Ct);
    }

    [Fact]
    public async Task UnMembroDiUnAltraDivisioneEntraSenzaAppartenere()
    {
        await using var services = BuildServices();
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<TourSystemDbContext>();
        var provisioner = scope.ServiceProvider.GetRequiredService<ILoginProvisioner>();

        await using var tx = await db.Database.BeginTransactionAsync();
        await SeedDivisionAsync(db);

        var esito = await provisioner.ProvisionAsync(
            new LoginIdentity(Vid, "Hans", "Muller", null, "CH", ["CH-DIR"]),
            Ct);

        Assert.Empty(esito.Roles);
        var utente = await db.Users.SingleAsync(u => u.Vid == Vid, Ct);
        Assert.Null(utente.DivisionId);

        await tx.RollbackAsync(Ct);
    }

    [Fact]
    public async Task OgniConcessioneEOgniRevocaLascianoUnaRigaDiAudit()
    {
        await using var services = BuildServices();
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<TourSystemDbContext>();
        var provisioner = scope.ServiceProvider.GetRequiredService<ILoginProvisioner>();

        await using var tx = await db.Database.BeginTransactionAsync();
        var divisionId = await SeedDivisionAsync(db);

        await provisioner.ProvisionAsync(
            new LoginIdentity(Vid, "Mario", "Rossi", null, "ZZ", ["ZZ-FOA3"]), Ct);

        var ruolo = await db.UserRoles
            .SingleAsync(r => r.Vid == Vid && r.Role == TourSystemRoles.TourManager, Ct);

        // La carica che ha prodotto il ruolo, non l'elenco: source_ref e' VARCHAR(32).
        Assert.Equal("ZZ-FOA3", ruolo.SourceRef);

        var concessione = await db.AuditEntries
            .SingleAsync(a => a.Action == AuditActions.RoleGranted && a.DivisionId == divisionId, Ct);

        Assert.Equal("user_role", concessione.Entity);
        Assert.Equal(ruolo.Id, concessione.EntityId);
        Assert.Null(concessione.ActorVid);        // ad agire e' il sistema, non una persona
        Assert.Contains("tour_manager", concessione.AfterJson ?? "", StringComparison.Ordinal);
        Assert.Contains("ZZ-FOA3", concessione.AfterJson ?? "", StringComparison.Ordinal);
        Assert.Null(concessione.BeforeJson);

        // Secondo login senza piu' la carica.
        await provisioner.ProvisionAsync(
            new LoginIdentity(Vid, "Mario", "Rossi", null, "ZZ", ["ZZ-AOA1"]), Ct);

        var revoca = await db.AuditEntries
            .SingleAsync(a => a.Action == AuditActions.RoleRevoked && a.DivisionId == divisionId, Ct);

        Assert.Equal(ruolo.Id, revoca.EntityId);
        Assert.Contains("tour_manager", revoca.BeforeJson ?? "", StringComparison.Ordinal);
        Assert.Contains("carica non", revoca.AfterJson ?? "", StringComparison.Ordinal);

        await tx.RollbackAsync(Ct);
    }

    [Fact]
    public async Task UnAccessoSenzaCambiamentiNonSporcaLAudit()
    {
        await using var services = BuildServices();
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<TourSystemDbContext>();
        var provisioner = scope.ServiceProvider.GetRequiredService<ILoginProvisioner>();

        await using var tx = await db.Database.BeginTransactionAsync();
        var divisionId = await SeedDivisionAsync(db);

        var identita = new LoginIdentity(Vid, "Mario", "Rossi", null, "ZZ", ["ZZ-FOA3"]);
        await provisioner.ProvisionAsync(identita, Ct);
        await provisioner.ProvisionAsync(identita, Ct);
        await provisioner.ProvisionAsync(identita, Ct);

        // Tre login, un ruolo, una riga sola: l'audit racconta i cambiamenti,
        // non le volte in cui qualcuno e' entrato.
        var righe = await db.AuditEntries.CountAsync(a => a.DivisionId == divisionId, Ct);
        Assert.Equal(1, righe);

        await tx.RollbackAsync(Ct);
    }

    private static async Task<int> SeedDivisionAsync(TourSystemDbContext db)
    {
        var division = new Division
        {
            Code = Divisione.Code,
            Name = Divisione.Name,
            Timezone = Divisione.Timezone,
            SettingsJson = "{}",
            CreatedAt = DateTime.UtcNow,
        };
        db.Divisions.Add(division);
        await db.SaveChangesAsync(Ct);
        return division.Id;
    }
}
