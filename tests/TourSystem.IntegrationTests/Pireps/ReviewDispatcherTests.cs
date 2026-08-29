using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TourSystem.Application.Airports;
using TourSystem.Application.Authorization;
using TourSystem.Application.Pireps;
using TourSystem.Domain.Entities;
using TourSystem.Domain.Entities.Pireps;
using TourSystem.Infrastructure;
using TourSystem.Infrastructure.Persistence;
using TourSystem.Infrastructure.Pireps;

namespace TourSystem.IntegrationTests.Pireps;

/// <summary>
/// Il lease della coda, su MariaDB vera (§7.6). Le prove sono quelle che il
/// documento promette a parole, e che senza un test resterebbero parole:
/// due validatori non prendono lo stesso PIREP, un lease scaduto torna a
/// chiunque, il token è quello che comanda, e <b>i propri PIREP non si vedono
/// nemmeno</b>.
/// </summary>
public sealed class ReviewDispatcherTests
{
    private static readonly CancellationToken Ct = CancellationToken.None;

    private const int Pilota = 999700;
    private const int Anna = 999701;
    private const int Bruno = 999702;

    /// <summary>
    /// Un orologio che si sposta a comando: senza, «il lease scade dopo trenta
    /// minuti» si proverebbe aspettandone trenta.
    /// </summary>
    private sealed class OrologioFinto(DateTimeOffset adesso) : TimeProvider
    {
        private DateTimeOffset _adesso = adesso;

        public override DateTimeOffset GetUtcNow() => _adesso;

        public void Avanza(TimeSpan quanto) => _adesso += quanto;
    }

    private static ServiceProvider BuildServices() =>
        new ServiceCollection()
            .AddLogging()
            .AddTourSystemPersistence(
                Environment.GetEnvironmentVariable("TOURSYSTEM_TEST_DB")
                ?? "Server=localhost;Port=3307;Database=toursystem;User Id=root;Password=dev",
                new DivisionOptions { Code = "ZQ" },
                new AirportsOptions { SyncOnStartup = false })
            .BuildServiceProvider();

    private static (TourSystemDbContext Db, ReviewDispatcher Coda, OrologioFinto Orologio)
        Apparecchia(AsyncServiceScope scope)
    {
        var db = scope.ServiceProvider.GetRequiredService<TourSystemDbContext>();
        var orologio = new OrologioFinto(new DateTimeOffset(2027, 4, 1, 12, 0, 0, TimeSpan.Zero));
        var coda = new ReviewDispatcher(db, new DivisionOptions { Code = "ZQ" }, orologio);
        return (db, coda, orologio);
    }

    private static async Task<int> SeminaAsync(TourSystemDbContext db, bool unmatched = false)
    {
        if (!await db.Divisions.AnyAsync(d => d.Code == "ZQ", Ct))
        {
            db.Divisions.Add(new Division
            {
                Code = "ZQ", Name = "Divisione di prova", Timezone = "UTC",
                SettingsJson = "{}", CreatedAt = DateTime.UtcNow,
            });
        }

        foreach (var vid in new[] { Pilota, Anna, Bruno })
        {
            if (!await db.Users.AnyAsync(u => u.Vid == vid, Ct))
            {
                db.Users.Add(new AppUser { Vid = vid, CreatedAt = DateTime.UtcNow });
            }
        }

        await db.SaveChangesAsync(Ct);

        var division = await db.Divisions.SingleAsync(d => d.Code == "ZQ", Ct);
        var pirep = new Pirep
        {
            DivisionId = division.Id,
            PilotVid = Pilota,
            Status = PirepStatuses.ReadyForReview,
            SubmittedAt = new DateTime(2027, 4, 1, 10, 0, 0, DateTimeKind.Utc),
            FlownDay = new DateOnly(2027, 4, 1),
            IsUnmatched = unmatched,
        };

        db.Pireps.Add(pirep);
        await db.SaveChangesAsync(Ct);
        return pirep.Id;
    }

    [Fact]
    public async Task DueValidatoriSulloStessoPirep_ilSecondoNonLoPrende()
    {
        await using var services = BuildServices();
        await using var scope = services.CreateAsyncScope();
        var (db, coda, _) = Apparecchia(scope);

        await using var tx = await db.Database.BeginTransactionAsync(Ct);
        var pirepId = await SeminaAsync(db);

        var anna = await coda.TakeAsync(pirepId, Anna, Ct);
        var bruno = await coda.TakeAsync(pirepId, Bruno, Ct);

        Assert.Equal(TakeOutcome.Taken, anna.Outcome);
        Assert.NotNull(anna.Token);

        Assert.Equal(TakeOutcome.HeldByOther, bruno.Outcome);
        Assert.Equal(Anna, bruno.HeldByVid);
        Assert.NotNull(bruno.HeldSince);
        Assert.Null(bruno.Token);

        // Il passaggio di stato resta scritto: niente sovrascritture.
        var passaggi = await db.PirepTransitions.CountAsync(t => t.PirepId == pirepId, Ct);
        Assert.Equal(1, passaggi);

        await tx.RollbackAsync(Ct);
    }

    [Fact]
    public async Task ScadutoIlLease_ilPirepTornaAChiunque()
    {
        await using var services = BuildServices();
        await using var scope = services.CreateAsyncScope();
        var (db, coda, orologio) = Apparecchia(scope);

        await using var tx = await db.Database.BeginTransactionAsync(Ct);
        var pirepId = await SeminaAsync(db);

        Assert.Equal(TakeOutcome.Taken, (await coda.TakeAsync(pirepId, Anna, Ct)).Outcome);
        Assert.Equal(TakeOutcome.HeldByOther, (await coda.TakeAsync(pirepId, Bruno, Ct)).Outcome);

        // Anna chiude la scheda e va a cena. Senza scadenza, il PIREP sarebbe
        // suo per sempre.
        orologio.Avanza(ReviewLease.Duration + TimeSpan.FromMinutes(1));

        var bruno = await coda.TakeAsync(pirepId, Bruno, Ct);
        Assert.Equal(TakeOutcome.Taken, bruno.Outcome);

        await tx.RollbackAsync(Ct);
    }

    [Fact]
    public async Task IlRinnovoVuoleIlTokenGiusto_eUnLeaseAncoraVivo()
    {
        await using var services = BuildServices();
        await using var scope = services.CreateAsyncScope();
        var (db, coda, orologio) = Apparecchia(scope);

        await using var tx = await db.Database.BeginTransactionAsync(Ct);
        var pirepId = await SeminaAsync(db);

        var anna = await coda.TakeAsync(pirepId, Anna, Ct);

        Assert.False(await coda.RenewAsync(pirepId, Anna, Guid.NewGuid(), Ct));
        Assert.True(await coda.RenewAsync(pirepId, Anna, anna.Token!.Value, Ct));

        // Rinnovato a metà strada, il lease riparte da capo.
        orologio.Avanza(ReviewLease.Duration - TimeSpan.FromMinutes(1));
        Assert.True(await coda.RenewAsync(pirepId, Anna, anna.Token!.Value, Ct));

        // Ma dopo la scadenza non si rinnova: si riprende dalla coda.
        orologio.Avanza(ReviewLease.Duration + TimeSpan.FromMinutes(1));
        Assert.False(await coda.RenewAsync(pirepId, Anna, anna.Token!.Value, Ct));

        await tx.RollbackAsync(Ct);
    }

    [Fact]
    public async Task RilasciareLoRimetteInCodaSubito()
    {
        await using var services = BuildServices();
        await using var scope = services.CreateAsyncScope();
        var (db, coda, _) = Apparecchia(scope);

        await using var tx = await db.Database.BeginTransactionAsync(Ct);
        var pirepId = await SeminaAsync(db);

        var anna = await coda.TakeAsync(pirepId, Anna, Ct);
        Assert.True(await coda.ReleaseAsync(pirepId, Anna, anna.Token!.Value, Ct));

        var bruno = await coda.TakeAsync(pirepId, Bruno, Ct);
        Assert.Equal(TakeOutcome.Taken, bruno.Outcome);

        db.ChangeTracker.Clear();
        var passaggi = await db.PirepTransitions
            .Where(t => t.PirepId == pirepId)
            .OrderBy(t => t.Id)
            .Select(t => t.ToStatus)
            .ToListAsync(Ct);

        Assert.Equal(
            [PirepStatuses.InReview, PirepStatuses.ReadyForReview, PirepStatuses.InReview],
            passaggi);

        await tx.RollbackAsync(Ct);
    }

    [Fact]
    public async Task IPropriPirepNonSiVedonoInCoda_eNonSiPrendono()
    {
        await using var services = BuildServices();
        await using var scope = services.CreateAsyncScope();
        var (db, coda, _) = Apparecchia(scope);

        await using var tx = await db.Database.BeginTransactionAsync(Ct);
        var pirepId = await SeminaAsync(db);

        // Il pilota di quel PIREP è anche validatore: è il caso normale, i
        // validatori sono piloti.
        var suoi = await coda.ListAsync(Pilota, Ct);
        Assert.DoesNotContain(suoi, e => e.PirepId == pirepId);

        var altrui = await coda.ListAsync(Anna, Ct);
        Assert.Contains(altrui, e => e.PirepId == pirepId);

        // E se ci arriva lo stesso — un vecchio link, un'altra scheda — se lo
        // sente dire, invece di sbattere contro il vincolo del server.
        var esito = await coda.TakeAsync(pirepId, Pilota, Ct);
        Assert.Equal(TakeOutcome.Own, esito.Outcome);

        await tx.RollbackAsync(Ct);
    }

    [Fact]
    public async Task GliUnmatchedStannoInCimaAllaCoda()
    {
        await using var services = BuildServices();
        await using var scope = services.CreateAsyncScope();
        var (db, coda, _) = Apparecchia(scope);

        await using var tx = await db.Database.BeginTransactionAsync(Ct);

        // Prima il PIREP normale, poi l'unmatched: per data sarebbe secondo.
        var normale = await SeminaAsync(db);
        var senzaVolo = await SeminaAsync(db, unmatched: true);

        var righe = await coda.ListAsync(Anna, Ct);
        var interessanti = righe.Where(e => e.PirepId == normale || e.PirepId == senzaVolo).ToList();

        Assert.Equal(senzaVolo, interessanti[0].PirepId);
        Assert.Equal(normale, interessanti[1].PirepId);

        await tx.RollbackAsync(Ct);
    }
}
