using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TourSystem.Application.Auditing;
using TourSystem.Application.Authorization;
using TourSystem.Domain.Entities;
using TourSystem.Infrastructure;
using TourSystem.Infrastructure.Identity;
using TourSystem.Infrastructure.Persistence;

namespace TourSystem.IntegrationTests.Identity;

/// <summary>
/// La lista di VID in configurazione. È una porta di servizio, quindi le prove
/// che contano sono due: che sia tracciata come un'assegnazione manuale, e che
/// si chiuda da sé quando il VID esce dalla lista.
/// </summary>
public sealed class BootstrapAdminReconcilerTests
{
    private const int Vid = 999124;
    private static readonly CancellationToken Ct = CancellationToken.None;

    private static ServiceProvider BuildServices(params int[] admins) =>
        new ServiceCollection()
            .AddLogging()
            .AddTourSystemPersistence(
                Environment.GetEnvironmentVariable("TOURSYSTEM_TEST_DB")
                ?? "Server=localhost;Port=3307;Database=toursystem;User Id=root;Password=dev",
                new DivisionOptions
                {
                    Code = "ZY",
                    Name = "Divisione di prova",
                    Timezone = "Europe/Rome",
                    BootstrapAdmins = admins,
                })
            .BuildServiceProvider();

    [Fact]
    public async Task IlVidInListaRiceveUnRuoloManualeMarcatoETracciato()
    {
        await using var services = BuildServices(Vid);
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<TourSystemDbContext>();
        var reconciler = scope.ServiceProvider.GetRequiredService<BootstrapAdminReconciler>();

        await using var tx = await db.Database.BeginTransactionAsync();
        var divisionId = await SeedDivisionAsync(db);

        await reconciler.ReconcileAsync(Ct);

        var ruolo = await db.UserRoles.SingleAsync(r => r.Vid == Vid, Ct);
        Assert.Equal(TourSystemRoles.DivisionAdmin, ruolo.Role);
        Assert.Equal(UserRoleSources.Manual, ruolo.Source);
        Assert.Equal(BootstrapAdminReconciler.Marker, ruolo.SourceRef);
        Assert.NotNull(ruolo.Reason);

        // Chi non ha mai fatto login non ha una riga utente: la FK la pretende.
        Assert.True(await db.Users.AnyAsync(u => u.Vid == Vid, Ct));

        var audit = await db.AuditEntries
            .SingleAsync(a => a.Action == AuditActions.RoleGranted && a.DivisionId == divisionId, Ct);
        Assert.Equal(ruolo.Id, audit.EntityId);
        Assert.Contains("bootstrap", audit.AfterJson ?? "", StringComparison.Ordinal);

        await tx.RollbackAsync(Ct);
    }

    [Fact]
    public async Task RiavviareNonDuplicaNulla()
    {
        await using var services = BuildServices(Vid);
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<TourSystemDbContext>();
        var reconciler = scope.ServiceProvider.GetRequiredService<BootstrapAdminReconciler>();

        await using var tx = await db.Database.BeginTransactionAsync();
        var divisionId = await SeedDivisionAsync(db);

        await reconciler.ReconcileAsync(Ct);
        await reconciler.ReconcileAsync(Ct);
        await reconciler.ReconcileAsync(Ct);

        Assert.Equal(1, await db.UserRoles.CountAsync(r => r.Vid == Vid, Ct));
        Assert.Equal(1, await db.AuditEntries.CountAsync(a => a.DivisionId == divisionId, Ct));

        await tx.RollbackAsync(Ct);
    }

    [Fact]
    public async Task TogliereIlVidDallaListaRevocaIlRuolo()
    {
        await using var conLista = BuildServices(Vid);
        await using var scope = conLista.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<TourSystemDbContext>();

        await using var tx = await db.Database.BeginTransactionAsync();
        var divisionId = await SeedDivisionAsync(db);

        await scope.ServiceProvider.GetRequiredService<BootstrapAdminReconciler>().ReconcileAsync(Ct);

        // Stessa transazione, stesso DbContext, lista vuota: è l'avvio dopo che
        // qualcuno ha tolto il VID dalla configurazione.
        var vuota = new DivisionOptions { Code = "ZY", Name = "Divisione di prova", Timezone = "Europe/Rome" };
        var reconciler = new BootstrapAdminReconciler(
            db,
            vuota,
            scope.ServiceProvider.GetRequiredService<IAuditLog>(),
            scope.ServiceProvider.GetRequiredService<TimeProvider>(),
            Microsoft.Extensions.Logging.Abstractions.NullLogger<BootstrapAdminReconciler>.Instance);

        await reconciler.ReconcileAsync(Ct);

        var ruolo = await db.UserRoles.SingleAsync(r => r.Vid == Vid, Ct);
        Assert.NotNull(ruolo.RevokedAt);
        Assert.Null(ruolo.ActiveKey);

        var revoca = await db.AuditEntries
            .SingleAsync(a => a.Action == AuditActions.RoleRevoked && a.DivisionId == divisionId, Ct);
        Assert.Contains("BootstrapAdmins", revoca.AfterJson ?? "", StringComparison.Ordinal);

        await tx.RollbackAsync(Ct);
    }

    private static async Task<int> SeedDivisionAsync(TourSystemDbContext db)
    {
        var division = new Division
        {
            Code = "ZY",
            Name = "Divisione di prova",
            Timezone = "Europe/Rome",
            SettingsJson = "{}",
            CreatedAt = DateTime.UtcNow,
        };
        db.Divisions.Add(division);
        await db.SaveChangesAsync(Ct);
        return division.Id;
    }
}
