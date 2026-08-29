using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TourSystem.Application.Airports;
using TourSystem.Application.Authoring;
using TourSystem.Application.Authorization;
using TourSystem.Domain.Entities;
using TourSystem.Domain.Entities.Authoring;
using TourSystem.Domain.Entities.Pireps;
using TourSystem.Infrastructure;
using TourSystem.Infrastructure.Authoring;
using TourSystem.Infrastructure.Persistence;

namespace TourSystem.IntegrationTests.Authoring;

/// <summary>
/// L'importazione vera, su MariaDB. Le prove che contano sono tre, e sono le
/// tre regole di ADR-028 e §5.2: rilanciare non cambia niente, una leg già
/// volata blocca tutto, e quello che sparisce dal file si ritira invece di
/// sparire dal database.
/// </summary>
public sealed class SeasonImporterTests
{
    private static readonly CancellationToken Ct = CancellationToken.None;
    private const short Anno = 2098;

    private static ServiceProvider BuildServices() =>
        new ServiceCollection()
            .AddLogging()
            .AddTourSystemPersistence(
                Environment.GetEnvironmentVariable("TOURSYSTEM_TEST_DB")
                ?? "Server=localhost;Port=3307;Database=toursystem;User Id=root;Password=dev",
                new DivisionOptions { Code = "ZV" },
                new AirportsOptions { SyncOnStartup = false })
            .BuildServiceProvider();

    private static PlannedTour Tour(string slug, string nome = "Nome") => new(
        new WorkbookLocation("Tour", 6), slug, null, TourKinds.Standalone, null, nome, null,
        new DateOnly(2098, 1, 1), new DateOnly(2098, 12, 31),
        "authored", "sequential", "linked", ["LIME"], false, false, "all", null, null,
        7, "warn", 720, true, 168, null, ["DH8D", "C208"], false, 10, null, null, null);

    private static PlannedLeg Leg(string tour, int no, string? titolo = "Prima leg") => new(
        new WorkbookLocation("Leg", 6), tour, no, null, null, titolo,
        "LIME", "LFLJ", null, null, null, 10, [], [], 130.1m, null);

    private static SeasonPlan Piano(
        IEnumerable<PlannedTour>? tours = null, IEnumerable<PlannedLeg>? legs = null) =>
        new("ZV", Anno, "Stagione di prova",
            tours?.ToList() ?? [Tour("prova")],
            legs?.ToList() ?? [Leg("prova", 1), Leg("prova", 2, "Seconda leg")],
            []);

    private static async Task SeedDivisionAsync(TourSystemDbContext db)
    {
        db.Divisions.Add(new Division
        {
            Code = "ZV", Name = "Divisione di prova", Timezone = "UTC",
            SettingsJson = "{}", CreatedAt = DateTime.UtcNow,
        });
        await db.SaveChangesAsync(Ct);
    }

    [Fact]
    public async Task LaPrimaImportazioneCreaTutto_eLaSecondaNonCambiaNiente()
    {
        await using var services = BuildServices();
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<TourSystemDbContext>();
        var importer = scope.ServiceProvider.GetRequiredService<SeasonImporter>();

        await using var tx = await db.Database.BeginTransactionAsync(Ct);
        await SeedDivisionAsync(db);

        var primo = await importer.ImportAsync(Piano(), ImportMode.Merge, "prima stesura", Ct);

        Assert.True(primo.Applied);
        Assert.Equal(1, primo.Counters.ToursCreated);
        Assert.Equal(2, primo.Counters.LegsCreated);

        // Hub e flotta di default seguono il tour.
        var tour = await db.Tours.SingleAsync(t => t.Slug == "prova", Ct);
        Assert.Equal(["LIME"], await db.TourHubs.Where(h => h.TourId == tour.Id)
            .Select(h => h.Icao).ToListAsync(Ct));
        Assert.Equal(2, await db.TourDefaultFleets.CountAsync(f => f.TourId == tour.Id, Ct));

        db.ChangeTracker.Clear();
        var secondo = await importer.ImportAsync(Piano(), ImportMode.Merge, "rilancio", Ct);

        Assert.True(secondo.Applied);
        Assert.Equal(0, secondo.Counters.ToursCreated);
        Assert.Equal(0, secondo.Counters.LegsCreated);
        Assert.True(secondo.Diff.ChangesNothing, "il secondo passaggio ha trovato differenze");
        Assert.Equal(2, await db.Legs.CountAsync(l => l.TourId == tour.Id, Ct));

        await tx.RollbackAsync(Ct);
    }

    [Fact]
    public async Task UnaLegGiaVolataBloccaTuttaLImportazione()
    {
        await using var services = BuildServices();
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<TourSystemDbContext>();
        var importer = scope.ServiceProvider.GetRequiredService<SeasonImporter>();

        await using var tx = await db.Database.BeginTransactionAsync(Ct);
        await SeedDivisionAsync(db);
        await importer.ImportAsync(Piano(), ImportMode.Merge, "prima stesura", Ct);

        var division = await db.Divisions.SingleAsync(d => d.Code == "ZV", Ct);
        var leg = await db.Legs.SingleAsync(l => l.LegNo == 1, Ct);
        db.Users.Add(new AppUser { Vid = 999500, CreatedAt = DateTime.UtcNow });
        await db.SaveChangesAsync(Ct);
        db.Pireps.Add(new Pirep
        {
            DivisionId = division.Id,
            PilotVid = 999500,
            LegId = leg.Id,
            TourId = leg.TourId,
            Status = PirepStatuses.Accepted,
            SubmittedAt = DateTime.UtcNow,
            FlownDay = DateOnly.FromDateTime(DateTime.UtcNow),
        });
        await db.SaveChangesAsync(Ct);

        // Qualcuno cambia la rotta di una leg che un pilota ha gia' volato.
        var cambiato = Piano(legs: [Leg("prova", 1, "Titolo cambiato"), Leg("prova", 2, "Seconda leg")]);
        var esito = await importer.ImportAsync(cambiato, ImportMode.Merge, "correzione", Ct);

        Assert.False(esito.Applied);
        Assert.Contains(esito.Refusals, r => r.Message.Contains("gia' stata volata", StringComparison.Ordinal));

        // E non e' stata applicata nemmeno la parte buona: il rifiuto e' in blocco.
        db.ChangeTracker.Clear();
        Assert.Equal("Prima leg", (await db.Legs.SingleAsync(l => l.Id == leg.Id, Ct)).Title);

        await tx.RollbackAsync(Ct);
    }

    [Fact]
    public async Task InModalitaIntegra_cioCheMancaNelFileNonSiTocca()
    {
        await using var services = BuildServices();
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<TourSystemDbContext>();
        var importer = scope.ServiceProvider.GetRequiredService<SeasonImporter>();

        await using var tx = await db.Database.BeginTransactionAsync(Ct);
        await SeedDivisionAsync(db);
        await importer.ImportAsync(Piano(), ImportMode.Merge, "prima stesura", Ct);

        db.ChangeTracker.Clear();
        var parziale = Piano(legs: [Leg("prova", 1)]);
        var esito = await importer.ImportAsync(parziale, ImportMode.Merge, "solo la prima", Ct);

        Assert.True(esito.Applied);
        Assert.Equal(0, esito.Counters.LegsRetired);
        Assert.Equal(0, esito.Counters.LegsDeleted);

        // La leg 2 e' ancora li', e ancora volabile.
        var seconda = await db.Legs.SingleAsync(l => l.LegNo == 2, Ct);
        Assert.True(seconda.IsActive);

        await tx.RollbackAsync(Ct);
    }

    [Fact]
    public async Task InModalitaSostituisci_suUnTourPubblicatoLaLegSiRitira_nonSiCancella()
    {
        await using var services = BuildServices();
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<TourSystemDbContext>();
        var importer = scope.ServiceProvider.GetRequiredService<SeasonImporter>();

        await using var tx = await db.Database.BeginTransactionAsync(Ct);
        await SeedDivisionAsync(db);
        await importer.ImportAsync(Piano(), ImportMode.Merge, "prima stesura", Ct);

        var tour = await db.Tours.SingleAsync(t => t.Slug == "prova", Ct);
        tour.Status = TourStatuses.Published;
        await db.SaveChangesAsync(Ct);
        db.ChangeTracker.Clear();

        var esito = await importer.ImportAsync(
            Piano(legs: [Leg("prova", 1)]), ImportMode.Replace, "tolta la seconda leg", Ct);

        Assert.True(esito.Applied);
        Assert.Equal(1, esito.Counters.LegsRetired);
        Assert.Equal(0, esito.Counters.LegsDeleted);

        var seconda = await db.Legs.SingleAsync(l => l.LegNo == 2, Ct);
        Assert.False(seconda.IsActive);      // ritirata: non volabile, ma esiste

        // E il perche' e' scritto: §5.2 non ammette modifiche mute dopo la pubblicazione.
        var amendment = await db.LegAmendments.SingleAsync(a => a.LegId == seconda.Id, Ct);
        Assert.Contains("ritirata", amendment.Reason, StringComparison.Ordinal);
        Assert.Contains("tolta la seconda leg", amendment.Reason, StringComparison.Ordinal);

        // E se torna nel file, torna volabile: il ritiro non e' una porta a senso unico.
        db.ChangeTracker.Clear();
        await importer.ImportAsync(Piano(), ImportMode.Replace, "rimessa", Ct);
        Assert.True((await db.Legs.SingleAsync(l => l.LegNo == 2, Ct)).IsActive);

        await tx.RollbackAsync(Ct);
    }

    [Fact]
    public async Task InModalitaSostituisci_suUnaBozzaLaLegSiCancellaDavvero()
    {
        await using var services = BuildServices();
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<TourSystemDbContext>();
        var importer = scope.ServiceProvider.GetRequiredService<SeasonImporter>();

        await using var tx = await db.Database.BeginTransactionAsync(Ct);
        await SeedDivisionAsync(db);
        await importer.ImportAsync(Piano(), ImportMode.Merge, "prima stesura", Ct);

        db.ChangeTracker.Clear();
        var esito = await importer.ImportAsync(
            Piano(legs: [Leg("prova", 1)]), ImportMode.Replace, "tolta la seconda", Ct);

        Assert.Equal(1, esito.Counters.LegsDeleted);
        Assert.Equal(0, esito.Counters.LegsRetired);

        // In bozza il file e' la verita': nessuno ha mai potuto volarla.
        Assert.False(await db.Legs.AnyAsync(l => l.LegNo == 2, Ct));

        await tx.RollbackAsync(Ct);
    }

    [Fact]
    public async Task UnTourInteroCheSparisceDalFileNonSiTocca_maSiVede()
    {
        await using var services = BuildServices();
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<TourSystemDbContext>();
        var importer = scope.ServiceProvider.GetRequiredService<SeasonImporter>();

        await using var tx = await db.Database.BeginTransactionAsync(Ct);
        await SeedDivisionAsync(db);
        await importer.ImportAsync(
            Piano(tours: [Tour("prova"), Tour("altro")], legs: [Leg("prova", 1), Leg("altro", 1)]),
            ImportMode.Merge, "due tour", Ct);

        db.ChangeTracker.Clear();
        var esito = await importer.ImportAsync(
            Piano(tours: [Tour("prova")], legs: [Leg("prova", 1)]),
            ImportMode.Replace, "un file con un tour solo", Ct);

        // Un tour che sparisce da un file e' quasi sempre un file sbagliato.
        Assert.True(esito.Applied);
        Assert.Contains(esito.Diff.Tours, t => t.Kind == ChangeKind.Missing && t.Slug == "altro");
        Assert.True(await db.Tours.AnyAsync(t => t.Slug == "altro", Ct));

        await tx.RollbackAsync(Ct);
    }
}
