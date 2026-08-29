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
/// La decisione, su MariaDB vera. Le prove sono le promesse di §7.2 e §7.6
/// punto 4: un rigetto senza motivo non passa, il motivo sta nel catalogo, uno
/// scostamento dalla soglia si spiega, e <b>il token comanda</b> — chi arriva
/// secondo con un lease scaduto non sovrascrive la decisione di chi è arrivato
/// primo.
/// </summary>
public sealed class PirepDeciderTests
{
    private static readonly CancellationToken Ct = CancellationToken.None;

    private const int Pilota = 999800;
    private const int Anna = 999801;
    private const int Bruno = 999802;
    private const string Motivo = "TEST_ROUTE_MISMATCH";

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
                new DivisionOptions { Code = "ZR" },
                new AirportsOptions { SyncOnStartup = false })
            .BuildServiceProvider();

    private static (TourSystemDbContext Db, ReviewDispatcher Coda, PirepDecider Decisore, OrologioFinto Orologio)
        Apparecchia(AsyncServiceScope scope)
    {
        var db = scope.ServiceProvider.GetRequiredService<TourSystemDbContext>();
        var orologio = new OrologioFinto(new DateTimeOffset(2027, 5, 2, 9, 0, 0, TimeSpan.Zero));
        return (
            db,
            new ReviewDispatcher(db, new DivisionOptions { Code = "ZR" }, orologio),
            new PirepDecider(db, orologio),
            orologio);
    }

    private static async Task<int> SeminaAsync(TourSystemDbContext db)
    {
        if (!await db.Divisions.AnyAsync(d => d.Code == "ZR", Ct))
        {
            db.Divisions.Add(new Division
            {
                Code = "ZR", Name = "Divisione di prova", Timezone = "UTC",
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

        if (!await db.ReasonCodes.AnyAsync(r => r.Code == Motivo, Ct))
        {
            db.ReasonCodes.Add(new ReasonCode
            {
                Code = Motivo,
                Category = "route",
                LabelIt = "Rotta difforme da quella prescritta",
                LabelEn = "Route does not match the prescribed one",
                DefaultSeverity = "warning",
            });
        }

        await db.SaveChangesAsync(Ct);

        var division = await db.Divisions.SingleAsync(d => d.Code == "ZR", Ct);
        var pirep = new Pirep
        {
            DivisionId = division.Id,
            PilotVid = Pilota,
            Status = PirepStatuses.ReadyForReview,
            SubmittedAt = new DateTime(2027, 5, 2, 8, 0, 0, DateTimeKind.Utc),
            FlownDay = new DateOnly(2027, 5, 1),
        };

        db.Pireps.Add(pirep);
        await db.SaveChangesAsync(Ct);
        return pirep.Id;
    }

    [Fact]
    public async Task UnRigettoSenzaMotivoNonPassa()
    {
        await using var services = BuildServices();
        await using var scope = services.CreateAsyncScope();
        var (db, coda, decisore, _) = Apparecchia(scope);

        await using var tx = await db.Database.BeginTransactionAsync(Ct);
        var pirepId = await SeminaAsync(db);
        var anna = await coda.TakeAsync(pirepId, Anna, Ct);

        var esito = await decisore.DecideAsync(
            pirepId, Anna, anna.Token!.Value,
            new Decision(DecisionKind.Reject, [], RecordSeverities.Rejection),
            Ct);

        Assert.Equal(DecisionStatus.Invalid, esito.Status);
        Assert.Contains(esito.Problems, p => p.Contains("almeno un motivo", StringComparison.Ordinal));

        // E il PIREP e' rimasto dov'era: un rifiuto di validazione non decide.
        db.ChangeTracker.Clear();
        var pirep = await db.Pireps.SingleAsync(p => p.Id == pirepId, Ct);
        Assert.Equal(PirepStatuses.InReview, pirep.Status);

        await tx.RollbackAsync(Ct);
    }

    [Fact]
    public async Task IlMotivoDeveStareInCatalogo()
    {
        await using var services = BuildServices();
        await using var scope = services.CreateAsyncScope();
        var (db, coda, decisore, _) = Apparecchia(scope);

        await using var tx = await db.Database.BeginTransactionAsync(Ct);
        var pirepId = await SeminaAsync(db);
        var anna = await coda.TakeAsync(pirepId, Anna, Ct);

        var esito = await decisore.DecideAsync(
            pirepId, Anna, anna.Token!.Value,
            new Decision(DecisionKind.Reject, ["MOTIVO_INVENTATO"], RecordSeverities.Rejection),
            Ct);

        Assert.Equal(DecisionStatus.Invalid, esito.Status);
        Assert.Contains(esito.Problems, p => p.Contains("fuori catalogo", StringComparison.Ordinal));

        await tx.RollbackAsync(Ct);
    }

    [Fact]
    public async Task ScostarsiDallaSogliaVuoleUnaRigaDiMotivo()
    {
        await using var services = BuildServices();
        await using var scope = services.CreateAsyncScope();
        var (db, coda, decisore, _) = Apparecchia(scope);

        await using var tx = await db.Database.BeginTransactionAsync(Ct);
        var pirepId = await SeminaAsync(db);
        var anna = await coda.TakeAsync(pirepId, Anna, Ct);

        // La soglia suggeriva il rigetto; Anna da' un warning. E' una sua
        // facolta' (§7.6.1), ma non e' muta.
        var muta = await decisore.DecideAsync(
            pirepId, Anna, anna.Token!.Value,
            new Decision(
                DecisionKind.Accept, [Motivo],
                Severity: RecordSeverities.Warning,
                SuggestedSeverity: RecordSeverities.Rejection),
            Ct);

        Assert.Equal(DecisionStatus.Invalid, muta.Status);
        Assert.Contains(muta.Problems, p => p.Contains("si scosta", StringComparison.Ordinal));

        var spiegata = await decisore.DecideAsync(
            pirepId, Anna, anna.Token!.Value,
            new Decision(
                DecisionKind.Accept, [Motivo],
                Severity: RecordSeverities.Warning,
                SuggestedSeverity: RecordSeverities.Rejection,
                DeviationReason: "Primo volo del pilota, deviazione minima e dichiarata."),
            Ct);

        Assert.Equal(DecisionStatus.Recorded, spiegata.Status);

        db.ChangeTracker.Clear();
        var record = await db.PilotRecords.SingleAsync(r => r.Id == spiegata.RecordId, Ct);
        Assert.Equal(RecordSeverities.Warning, record.Severity);
        Assert.Equal(RecordSeverities.Rejection, record.SuggestedSeverity);
        Assert.NotNull(record.DeviationReason);

        await tx.RollbackAsync(Ct);
    }

    [Fact]
    public async Task UnRigettoLasciaLaRigaDiDossierConIlSuoMotivo()
    {
        await using var services = BuildServices();
        await using var scope = services.CreateAsyncScope();
        var (db, coda, decisore, _) = Apparecchia(scope);

        await using var tx = await db.Database.BeginTransactionAsync(Ct);
        var pirepId = await SeminaAsync(db);
        var anna = await coda.TakeAsync(pirepId, Anna, Ct);

        var esito = await decisore.DecideAsync(
            pirepId, Anna, anna.Token!.Value,
            new Decision(
                DecisionKind.Reject, [Motivo],
                Severity: RecordSeverities.Rejection,
                Comment: "La rotta non e' quella prescritta.",
                Note: "Seconda volta in due mesi."),
            Ct);

        Assert.Equal(DecisionStatus.Recorded, esito.Status);

        db.ChangeTracker.Clear();
        var pirep = await db.Pireps.SingleAsync(p => p.Id == pirepId, Ct);
        Assert.Equal(PirepStatuses.Rejected, pirep.Status);
        Assert.Equal(Anna, pirep.DecidedByVid);
        Assert.NotNull(pirep.DecidedAt);

        // Il lease e' finito insieme alla decisione.
        Assert.Null(pirep.LockToken);
        Assert.Null(pirep.LockExpiresAt);

        var record = await db.PilotRecords.SingleAsync(r => r.PirepId == pirepId, Ct);
        Assert.Equal(RecordSeverities.Rejection, record.Severity);

        // La data del dossier e' il giorno del VOLO, non quello della decisione.
        Assert.Equal(new DateOnly(2027, 5, 1), record.OccurredOn);

        var motivi = await db.PilotRecordReasons
            .Where(r => r.RecordId == record.Id)
            .Select(r => r.ReasonCode)
            .ToListAsync(Ct);
        Assert.Equal([Motivo], motivi);

        await tx.RollbackAsync(Ct);
    }

    [Fact]
    public async Task UnAccettazionePulitaNonLasciaNienteNelDossier()
    {
        await using var services = BuildServices();
        await using var scope = services.CreateAsyncScope();
        var (db, coda, decisore, _) = Apparecchia(scope);

        await using var tx = await db.Database.BeginTransactionAsync(Ct);
        var pirepId = await SeminaAsync(db);
        var anna = await coda.TakeAsync(pirepId, Anna, Ct);

        var esito = await decisore.DecideAsync(
            pirepId, Anna, anna.Token!.Value,
            new Decision(DecisionKind.Accept, [], Comment: "Tutto in ordine."),
            Ct);

        Assert.Equal(DecisionStatus.Recorded, esito.Status);
        Assert.Null(esito.RecordId);

        db.ChangeTracker.Clear();
        Assert.Equal(
            PirepStatuses.Accepted,
            (await db.Pireps.SingleAsync(p => p.Id == pirepId, Ct)).Status);
        Assert.False(await db.PilotRecords.AnyAsync(r => r.PirepId == pirepId, Ct));

        await tx.RollbackAsync(Ct);
    }

    [Fact]
    public async Task ChiArrivaSecondoConUnLeaseScadutoNonSovrascrive()
    {
        await using var services = BuildServices();
        await using var scope = services.CreateAsyncScope();
        var (db, coda, decisore, orologio) = Apparecchia(scope);

        await using var tx = await db.Database.BeginTransactionAsync(Ct);
        var pirepId = await SeminaAsync(db);

        // Anna prende il PIREP e si mette a scrivere il commento.
        var anna = await coda.TakeAsync(pirepId, Anna, Ct);

        // Ci mette troppo: il lease scade e Bruno se lo prende e lo decide.
        orologio.Avanza(ReviewLease.Duration + TimeSpan.FromMinutes(1));
        var bruno = await coda.TakeAsync(pirepId, Bruno, Ct);
        Assert.Equal(TakeOutcome.Taken, bruno.Outcome);

        var suo = await decisore.DecideAsync(
            pirepId, Bruno, bruno.Token!.Value,
            new Decision(DecisionKind.Accept, [], Comment: "Va bene."),
            Ct);
        Assert.Equal(DecisionStatus.Recorded, suo.Status);

        // Anna preme «rigetta» adesso. Il suo token non vale piu'.
        var tardiva = await decisore.DecideAsync(
            pirepId, Anna, anna.Token!.Value,
            new Decision(DecisionKind.Reject, [Motivo], RecordSeverities.Rejection),
            Ct);

        Assert.Equal(DecisionStatus.Conflict, tardiva.Status);

        db.ChangeTracker.Clear();
        var pirep = await db.Pireps.SingleAsync(p => p.Id == pirepId, Ct);
        Assert.Equal(PirepStatuses.Accepted, pirep.Status);
        Assert.Equal(Bruno, pirep.DecidedByVid);
        Assert.False(await db.PilotRecords.AnyAsync(r => r.PirepId == pirepId, Ct));

        await tx.RollbackAsync(Ct);
    }
}
