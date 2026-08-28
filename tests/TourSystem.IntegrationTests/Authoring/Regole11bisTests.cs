using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TourSystem.Application.Airports;
using TourSystem.Application.Authoring;
using TourSystem.Application.Authorization;
using TourSystem.Domain.Entities;
using TourSystem.Domain.Entities.Authoring;
using TourSystem.Infrastructure;
using TourSystem.Infrastructure.Authoring;
using TourSystem.Infrastructure.Persistence;

namespace TourSystem.IntegrationTests.Authoring;

/// <summary>
/// Le regole di §11bis <b>hanno due implementazioni</b>: una in
/// <see cref="SeasonPlanInterpreter"/>, che guarda il file prima di scrivere, e
/// una in <see cref="TourPublicationChecker"/>, che guarda il database prima di
/// pubblicare. Servono entrambe — un tour si costruisce anche senza passare da un
/// file — ma due implementazioni della stessa regola si allontanano in silenzio,
/// e del disallineamento ci si accorge nel modo peggiore: un tour che entra
/// dall'import e poi non si pubblica, o uno che il file rifiuta e la
/// pubblicazione accetta.
/// <para>
/// Questo file mette le due strade <b>una accanto all'altra</b>. Ogni prova
/// costruisce la stessa violazione due volte, in un foglio e in una tabella, e
/// pretende che tutte e due la fermino. Non toglie la duplicazione: rende
/// rumorosa la divergenza, che è la cosa che fa danno.
/// </para>
/// </summary>
public sealed class Regole11bisTests
{
    private static readonly CancellationToken Ct = CancellationToken.None;

    // ─── Il lato «file»: l'interprete, che non vede nessun database ──────────

    private sealed class Catalogo : IAirportLookup
    {
        private readonly Dictionary<string, GeoPoint> _punti = new(StringComparer.OrdinalIgnoreCase)
        {
            ["LIME"] = new(45.6739, 9.7042),
            ["LFLJ"] = new(45.396999, 6.63472),
        };

        public bool TryGetPosition(string icao, out GeoPoint position) =>
            _punti.TryGetValue(icao, out position);
    }

    private static readonly WorkbookLocation Dove = new("Tour", 6);

    private static TourRow Riga(
        string slug, string? padre = null, string? requiredSubtours = null,
        string starts = "2094-01-01", string ends = "2094-12-31",
        string? completion = null, string? requiredNm = null) =>
        new(Dove, slug, padre, requiredSubtours, "Nome di " + slug, null, starts, ends,
            null, null, null, null, null, null, completion, null, requiredNm,
            null, null, null, null, null, null, null, null, null, null, null, null, null, null,
            null, null, null, null, null, null);

    private static LegRow RigaLeg(string tour, string legNo) =>
        new(new WorkbookLocation("Leg", 6), tour, legNo, null, null, "Prova",
            "LIME", "LFLJ", null, null, null, null, null, null, null);

    private static SeasonPlanResult DalFile(
        IEnumerable<TourRow> tours, IEnumerable<LegRow>? legs = null)
    {
        var wb = new SeasonWorkbook(
            new SeasonSheet("ZU", "2094", "Stagione 2094"),
            [.. tours], [.. legs ?? []], [], [], [], []);

        return new SeasonPlanInterpreter(new Catalogo()).Interpret(wb, "ZU");
    }

    // ─── Il lato «database»: il controllo di pubblicazione ───────────────────

    private static ServiceProvider BuildServices() =>
        new ServiceCollection()
            .AddLogging()
            .AddTourSystemPersistence(
                Environment.GetEnvironmentVariable("TOURSYSTEM_TEST_DB")
                ?? "Server=localhost;Port=3307;Database=toursystem;User Id=root;Password=dev",
                new DivisionOptions { Code = "ZU", Languages = [] },
                new AirportsOptions { SyncOnStartup = false })
            .BuildServiceProvider();

    private static async Task<Season> SeedStagioneAsync(TourSystemDbContext db)
    {
        await CatalogoDiProva.AssicuraAsync(db, Ct);

        var division = new Division
        {
            Code = "ZU", Name = "Divisione di prova", Timezone = "UTC",
            SettingsJson = "{}", CreatedAt = DateTime.UtcNow,
        };
        db.Divisions.Add(division);
        await db.SaveChangesAsync(Ct);

        var season = new Season
        {
            DivisionId = division.Id, Year = 2094, Name = "2094",
            Status = SeasonStatuses.Planning, CreatedAt = DateTime.UtcNow,
        };
        db.Seasons.Add(season);
        await db.SaveChangesAsync(Ct);
        return season;
    }

    private static async Task<Tour> AggiungiAsync(
        TourSystemDbContext db, Season season, string slug,
        string kind = TourKinds.Standalone, int? padre = null, int? requiredSubtours = null,
        string completion = "all", int? requiredNm = null,
        DateOnly? dal = null, DateOnly? al = null)
    {
        var tour = new Tour
        {
            DivisionId = season.DivisionId, SeasonId = season.Id, Slug = slug,
            Name = "Nome di " + slug, Status = TourStatuses.Draft, Kind = kind,
            ParentTourId = padre, RequiredSubtours = requiredSubtours,
            CompletionMode = completion, RequiredNm = requiredNm,
            StartsOn = dal ?? new DateOnly(2094, 1, 1),
            EndsOn = al ?? new DateOnly(2094, 12, 31),
        };
        db.Tours.Add(tour);
        await db.SaveChangesAsync(Ct);

        db.TourTranslations.Add(new TourTranslation
        {
            TourId = tour.Id, Lang = "en", DescriptionHtml = "<p>Description</p>",
            UpdatedAt = DateTime.UtcNow,
        });
        await db.SaveChangesAsync(Ct);

        return tour;
    }

    private static async Task LegAsync(TourSystemDbContext db, Tour tour, int legNo)
    {
        db.Legs.Add(new Leg
        {
            TourId = tour.Id, LegNo = legNo, Title = "Prova", TourKind = tour.Kind,
            DepIcao = "LIME", ArrIcao = "LFLJ", DistanceNm = 130.1m, Points = 10,
        });
        await db.SaveChangesAsync(Ct);
    }

    // ─── Regola 1: un contenitore vuole almeno due subtour ───────────────────

    [Fact]
    public async Task Regola1_unContenitoreConUnFiglioSolo_loFermanoTutteEDue()
    {
        var dalFile = DalFile(
        [
            Riga("padre", requiredSubtours: "1", completion: "any_n"),
            Riga("figlio", padre: "padre"),
        ], [RigaLeg("figlio", "1")]);

        Assert.True(dalFile.HasErrors);
        Assert.Contains(dalFile.Issues, i =>
            i.Message.Contains("ne servono almeno due", StringComparison.Ordinal));

        await using var services = BuildServices();
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<TourSystemDbContext>();
        var checker = scope.ServiceProvider.GetRequiredService<TourPublicationChecker>();

        await using var tx = await db.Database.BeginTransactionAsync(Ct);
        var season = await SeedStagioneAsync(db);
        var padre = await AggiungiAsync(
            db, season, "padre", TourKinds.Container, requiredSubtours: 1, completion: "any_n");
        var figlio = await AggiungiAsync(db, season, "figlio", TourKinds.Subtour, padre: padre.Id);
        await LegAsync(db, figlio, 1);

        var report = await checker.CheckAsync(padre.Id, Ct);

        Assert.False(report!.CanPublish);
        Assert.Contains(report.Checks, c => c.Code == "container_too_few");

        await tx.RollbackAsync(Ct);
    }

    // ─── Regola 2: required_subtours non supera il numero dei figli ──────────

    [Fact]
    public async Task Regola2_unTraguardoDiSubtourIrraggiungibile_loFermanoTutteEDue()
    {
        var dalFile = DalFile(
        [
            Riga("padre", requiredSubtours: "3", completion: "any_n"),
            Riga("a", padre: "padre"),
            Riga("b", padre: "padre"),
        ], [RigaLeg("a", "1"), RigaLeg("b", "1")]);

        Assert.True(dalFile.HasErrors);
        Assert.Contains(dalFile.Issues, i =>
            i.Message.Contains("nessuno potrebbe completarlo", StringComparison.Ordinal));

        await using var services = BuildServices();
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<TourSystemDbContext>();
        var checker = scope.ServiceProvider.GetRequiredService<TourPublicationChecker>();

        await using var tx = await db.Database.BeginTransactionAsync(Ct);
        var season = await SeedStagioneAsync(db);
        var padre = await AggiungiAsync(
            db, season, "padre", TourKinds.Container, requiredSubtours: 3, completion: "any_n");
        var a = await AggiungiAsync(db, season, "a", TourKinds.Subtour, padre: padre.Id);
        var b = await AggiungiAsync(db, season, "b", TourKinds.Subtour, padre: padre.Id);
        await LegAsync(db, a, 1);
        await LegAsync(db, b, 1);

        var report = await checker.CheckAsync(padre.Id, Ct);

        Assert.False(report!.CanPublish);
        Assert.Contains(report.Checks, c => c.Code == "container_unreachable");

        await tx.RollbackAsync(Ct);
    }

    // ─── Regola 3: le date del subtour stanno dentro quelle del padre ────────

    [Fact]
    public async Task Regola3_unSubtourVolabileQuandoIlPadreEChiuso_loFermanoTutteEDue()
    {
        var dalFile = DalFile(
        [
            Riga("padre", requiredSubtours: "2", completion: "any_n",
                starts: "2094-03-01", ends: "2094-06-30"),
            Riga("a", padre: "padre", starts: "2094-03-01", ends: "2094-12-31"),
            Riga("b", padre: "padre", starts: "2094-03-01", ends: "2094-06-30"),
        ], [RigaLeg("a", "1"), RigaLeg("b", "1")]);

        Assert.True(dalFile.HasErrors);
        Assert.Contains(dalFile.Issues, i =>
            i.Message.Contains("esce dal periodo", StringComparison.Ordinal));

        await using var services = BuildServices();
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<TourSystemDbContext>();
        var checker = scope.ServiceProvider.GetRequiredService<TourPublicationChecker>();

        await using var tx = await db.Database.BeginTransactionAsync(Ct);
        var season = await SeedStagioneAsync(db);
        var padre = await AggiungiAsync(
            db, season, "padre", TourKinds.Container, requiredSubtours: 2, completion: "any_n",
            dal: new DateOnly(2094, 3, 1), al: new DateOnly(2094, 6, 30));
        var a = await AggiungiAsync(
            db, season, "a", TourKinds.Subtour, padre: padre.Id,
            dal: new DateOnly(2094, 3, 1), al: new DateOnly(2094, 12, 31));
        var b = await AggiungiAsync(
            db, season, "b", TourKinds.Subtour, padre: padre.Id,
            dal: new DateOnly(2094, 3, 1), al: new DateOnly(2094, 6, 30));
        await LegAsync(db, a, 1);
        await LegAsync(db, b, 1);

        var report = await checker.CheckAsync(padre.Id, Ct);

        Assert.False(report!.CanPublish);
        Assert.Contains(report.Checks, c => c.Code == "subtour_outside_a");

        await tx.RollbackAsync(Ct);
    }

    // ─── Regola 5: un traguardo in miglia che non si raggiunge mai ───────────

    [Fact]
    public async Task Regola5_unTraguardoInMigliaIrraggiungibile_loFermanoTutteEDue()
    {
        var dalFile = DalFile(
            [Riga("miglia", completion: "distance", requiredNm: "5000")],
            [RigaLeg("miglia", "1")]);

        Assert.True(dalFile.HasErrors);
        Assert.Contains(dalFile.Issues, i =>
            i.Message.Contains("non si raggiunge nemmeno volandole tutte", StringComparison.Ordinal));

        await using var services = BuildServices();
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<TourSystemDbContext>();
        var checker = scope.ServiceProvider.GetRequiredService<TourPublicationChecker>();

        await using var tx = await db.Database.BeginTransactionAsync(Ct);
        var season = await SeedStagioneAsync(db);
        var tour = await AggiungiAsync(
            db, season, "miglia", completion: "distance", requiredNm: 5000);
        await LegAsync(db, tour, 1);

        var report = await checker.CheckAsync(tour.Id, Ct);

        Assert.False(report!.CanPublish);
        Assert.Contains(report.Checks, c => c.Code == "distance_unreachable");

        await tx.RollbackAsync(Ct);
    }

    // ─── E il caso legittimo: nessuna delle due si inventa un problema ───────

    [Fact]
    public async Task UnContenitoreFattoBene_passaDaTutteEDue()
    {
        var dalFile = DalFile(
        [
            Riga("padre", requiredSubtours: "2", completion: "any_n"),
            Riga("a", padre: "padre"),
            Riga("b", padre: "padre"),
        ], [RigaLeg("a", "1"), RigaLeg("b", "1")]);

        Assert.False(dalFile.HasErrors, string.Join("\n", dalFile.Issues));

        await using var services = BuildServices();
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<TourSystemDbContext>();
        var checker = scope.ServiceProvider.GetRequiredService<TourPublicationChecker>();

        await using var tx = await db.Database.BeginTransactionAsync(Ct);
        var season = await SeedStagioneAsync(db);
        var padre = await AggiungiAsync(
            db, season, "padre", TourKinds.Container, requiredSubtours: 2, completion: "any_n");
        var a = await AggiungiAsync(db, season, "a", TourKinds.Subtour, padre: padre.Id);
        var b = await AggiungiAsync(db, season, "b", TourKinds.Subtour, padre: padre.Id);
        await LegAsync(db, a, 1);
        await LegAsync(db, b, 1);

        var report = await checker.CheckAsync(padre.Id, Ct);

        Assert.True(report!.CanPublish, string.Join("; ", report.Blocking.Select(c => c.Message)));

        await tx.RollbackAsync(Ct);
    }
}
