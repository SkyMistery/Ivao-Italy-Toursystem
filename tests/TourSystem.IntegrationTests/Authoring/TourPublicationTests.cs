using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using TourSystem.Application.Airports;
using TourSystem.Application.Auditing;
using TourSystem.Application.Authoring;
using TourSystem.Application.Authorization;
using TourSystem.Domain.Entities;
using TourSystem.Domain.Entities.Authoring;
using TourSystem.Infrastructure;
using TourSystem.Infrastructure.Authoring;
using TourSystem.Infrastructure.Persistence;

namespace TourSystem.IntegrationTests.Authoring;

/// <summary>
/// I controlli prima della pubblicazione: le regole di §11bis, quelle che il
/// database non può imporre. Pubblicare è la cosa che si disfa peggio, e questi
/// sono i controlli che stanno fra un tour scritto male e i piloti.
/// </summary>
public sealed class TourPublicationTests
{
    private static readonly CancellationToken Ct = CancellationToken.None;

    /// <summary>Un attore con un VID vero: serve a provare chi approva che cosa.</summary>
    private sealed class Attore(int? vid) : ICurrentActorAccessor
    {
        public AuditActor Current { get; } = new(vid, null);
    }

    private static ServiceProvider BuildServices(
        bool autoapprovazione = false, int? attore = null)
    {
        var services = new ServiceCollection().AddLogging();

        // Registrato PRIMA della persistenza, come fa Program.cs: quella usa
        // TryAdd per l'attore di sistema, quindi chi arriva prima vince.
        services.AddScoped<ICurrentActorAccessor>(_ => new Attore(attore));

        return services
            .AddTourSystemPersistence(
                Environment.GetEnvironmentVariable("TOURSYSTEM_TEST_DB")
                ?? "Server=localhost;Port=3307;Database=toursystem;User Id=root;Password=dev",
                new DivisionOptions
                {
                    Code = "ZS",
                    Languages = ["it"],
                    AllowSelfApproval = autoapprovazione,
                },
                new AirportsOptions { SyncOnStartup = false })
            .BuildServiceProvider();
    }

    private static async Task<Tour> SeedAsync(
        TourSystemDbContext db,
        bool conInglese = true,
        bool conLeg = true,
        string completion = "all",
        int? requiredNm = null,
        int? scrittoDa = null)
    {
        await CatalogoDiProva.AssicuraAsync(db, Ct);

        var division = new Division
        {
            Code = "ZS", Name = "Divisione di prova", Timezone = "UTC",
            SettingsJson = "{}", CreatedAt = DateTime.UtcNow,
        };
        db.Divisions.Add(division);
        await db.SaveChangesAsync(Ct);

        var season = new Season
        {
            DivisionId = division.Id, Year = 2095, Name = "2095",
            Status = SeasonStatuses.Planning, CreatedAt = DateTime.UtcNow,
        };
        db.Seasons.Add(season);
        await db.SaveChangesAsync(Ct);

        var tour = new Tour
        {
            DivisionId = division.Id, SeasonId = season.Id, Slug = "prova",
            Name = "Tour di prova", Status = TourStatuses.Draft,
            StartsOn = new DateOnly(2095, 1, 1), EndsOn = new DateOnly(2095, 12, 31),
            CompletionMode = completion, RequiredNm = requiredNm,
            CreatedBy = scrittoDa,
        };
        db.Tours.Add(tour);
        await db.SaveChangesAsync(Ct);

        if (conInglese)
        {
            db.TourTranslations.Add(new TourTranslation
            {
                TourId = tour.Id, Lang = "en", DescriptionHtml = "<p>Twelve hard airports</p>",
                UpdatedAt = DateTime.UtcNow,
            });
        }

        if (conLeg)
        {
            db.Legs.Add(new Leg
            {
                TourId = tour.Id, LegNo = 1, Title = "Prima",
                DepIcao = "LIME", ArrIcao = "LFLJ", DistanceNm = 130.1m, Points = 10,
            });
        }

        await db.SaveChangesAsync(Ct);
        return tour;
    }

    [Fact]
    public async Task SenzaLIngleseNonSiPubblica()
    {
        await using var services = BuildServices();
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<TourSystemDbContext>();
        var checker = scope.ServiceProvider.GetRequiredService<TourPublicationChecker>();
        var publisher = scope.ServiceProvider.GetRequiredService<TourPublisher>();

        await using var tx = await db.Database.BeginTransactionAsync(Ct);
        var tour = await SeedAsync(db, conInglese: false);

        var report = await checker.CheckAsync(tour.Id, Ct);

        Assert.NotNull(report);
        Assert.False(report.CanPublish);
        Assert.Contains(report.Checks, c => c.Code == "english_missing");

        // E il rifiuto non e' solo un avviso: la pubblicazione non avviene. Il tour
        // passa prima per la revisione, altrimenti a fermarlo sarebbe la regola dei
        // quattro occhi e questo test proverebbe un'altra cosa.
        await publisher.SubmitForReviewAsync(tour.Id, Ct);
        var esito = await publisher.PublishAsync(tour.Id, null, Ct);
        Assert.False(esito.Done);
        Assert.Contains(esito.Problems, p => p.Contains("inglese", StringComparison.Ordinal));

        // Resta dov'era: il rifiuto non fa avanzare niente.
        db.ChangeTracker.Clear();
        Assert.Equal(TourStatuses.Review, (await db.Tours.SingleAsync(t => t.Id == tour.Id, Ct)).Status);

        await tx.RollbackAsync(Ct);
    }

    [Fact]
    public async Task UnaLinguaDivisionaleMancanteEUnAvviso_nonUnBlocco()
    {
        await using var services = BuildServices();
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<TourSystemDbContext>();
        var checker = scope.ServiceProvider.GetRequiredService<TourPublicationChecker>();

        await using var tx = await db.Database.BeginTransactionAsync(Ct);
        var tour = await SeedAsync(db);   // c'e' l'inglese, manca l'italiano

        var report = await checker.CheckAsync(tour.Id, Ct);

        Assert.True(report!.CanPublish);
        Assert.Contains(report.Checks, c =>
            c.Code == "translation_missing_it" && c.Severity == PublicationSeverity.Warning);

        await tx.RollbackAsync(Ct);
    }

    [Fact]
    public async Task UnTourSenzaLegNonSiPubblica()
    {
        await using var services = BuildServices();
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<TourSystemDbContext>();
        var checker = scope.ServiceProvider.GetRequiredService<TourPublicationChecker>();

        await using var tx = await db.Database.BeginTransactionAsync(Ct);
        var tour = await SeedAsync(db, conLeg: false);

        var report = await checker.CheckAsync(tour.Id, Ct);

        Assert.False(report!.CanPublish);
        Assert.Contains(report.Checks, c => c.Code == "no_legs");

        await tx.RollbackAsync(Ct);
    }

    [Fact]
    public async Task UnTraguardoInMigliaIrraggiungibileNonSiPubblica()
    {
        await using var services = BuildServices();
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<TourSystemDbContext>();
        var checker = scope.ServiceProvider.GetRequiredService<TourPublicationChecker>();

        await using var tx = await db.Database.BeginTransactionAsync(Ct);
        var tour = await SeedAsync(db, completion: "distance", requiredNm: 5000);

        var report = await checker.CheckAsync(tour.Id, Ct);

        Assert.False(report!.CanPublish);
        Assert.Contains(report.Checks, c => c.Code == "distance_unreachable");

        await tx.RollbackAsync(Ct);
    }

    [Fact]
    public async Task IParametriScostatiDalDefaultSiElencano_perche_nessunoPuoVerificarli()
    {
        await using var services = BuildServices();
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<TourSystemDbContext>();
        var checker = scope.ServiceProvider.GetRequiredService<TourPublicationChecker>();

        await using var tx = await db.Database.BeginTransactionAsync(Ct);
        var tour = await SeedAsync(db);

        // E' il difetto trovato sul campo il 28/08/2026: due tour con tolleranze
        // diverse dal regolamento, e nessuno dei due scritto da nessuna parte.
        tour.ReportDeadlineDays = 20;
        tour.AllowDiversion = false;
        await db.SaveChangesAsync(Ct);

        var report = await checker.CheckAsync(tour.Id, Ct);

        Assert.Equal(2, report!.Deviations.Count);
        Assert.Contains(report.Deviations, d => d.DivisionDefault == "7" && d.TourValue == "20");
        Assert.Contains(report.Deviations, d => d.TourValue == "no");

        // Non blocca: e' un promemoria, perche' nessuna macchina puo' dire se
        // quel numero e' stato scritto nel regolamento del tour.
        Assert.True(report.CanPublish);

        await tx.RollbackAsync(Ct);
    }

    [Fact]
    public async Task IlFlussoVaDaBozzaARevisioneAPubblicato()
    {
        await using var services = BuildServices();
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<TourSystemDbContext>();
        var publisher = scope.ServiceProvider.GetRequiredService<TourPublisher>();

        await using var tx = await db.Database.BeginTransactionAsync(Ct);
        var tour = await SeedAsync(db);

        Assert.True((await publisher.SubmitForReviewAsync(tour.Id, Ct)).Done);
        db.ChangeTracker.Clear();
        Assert.Equal(TourStatuses.Review, (await db.Tours.SingleAsync(t => t.Id == tour.Id, Ct)).Status);

        var esito = await publisher.PublishAsync(tour.Id, null, Ct);
        Assert.True(esito.Done, string.Join("; ", esito.Problems));

        db.ChangeTracker.Clear();
        var pubblicato = await db.Tours.SingleAsync(t => t.Id == tour.Id, Ct);
        Assert.Equal(TourStatuses.Published, pubblicato.Status);
        Assert.NotNull(pubblicato.PublishedAt);

        // E non si ripubblica.
        Assert.False((await publisher.PublishAsync(tour.Id, null, Ct)).Done);

        await tx.RollbackAsync(Ct);
    }

    [Fact]
    public async Task UnaDataFuturaProgramma_invecediPubblicare()
    {
        await using var services = BuildServices();
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<TourSystemDbContext>();
        var publisher = scope.ServiceProvider.GetRequiredService<TourPublisher>();

        await using var tx = await db.Database.BeginTransactionAsync(Ct);
        var tour = await SeedAsync(db);
        await publisher.SubmitForReviewAsync(tour.Id, Ct);

        var quando = DateTime.UtcNow.AddDays(30);
        var esito = await publisher.PublishAsync(tour.Id, quando, Ct);

        Assert.True(esito.Done);
        Assert.Equal(TourStatuses.Scheduled, esito.Status);

        db.ChangeTracker.Clear();
        var programmato = await db.Tours.SingleAsync(t => t.Id == tour.Id, Ct);
        Assert.NotNull(programmato.PublishAt);
        Assert.Null(programmato.PublishedAt);

        // E si puo' ancora riportare in bozza.
        Assert.True((await publisher.BackToDraftAsync(tour.Id, Ct)).Done);

        await tx.RollbackAsync(Ct);
    }

    [Fact]
    public async Task UnTourPubblicatoNonTornaInBozza_siSospende()
    {
        await using var services = BuildServices();
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<TourSystemDbContext>();
        var publisher = scope.ServiceProvider.GetRequiredService<TourPublisher>();

        await using var tx = await db.Database.BeginTransactionAsync(Ct);
        var tour = await SeedAsync(db);
        await publisher.SubmitForReviewAsync(tour.Id, Ct);
        await publisher.PublishAsync(tour.Id, null, Ct);
        db.ChangeTracker.Clear();

        var esito = await publisher.BackToDraftAsync(tour.Id, Ct);

        Assert.False(esito.Done);
        Assert.Contains(esito.Problems, p =>
            p.Contains("i piloti lo hanno già visto", StringComparison.Ordinal));

        await tx.RollbackAsync(Ct);
    }

    // ─── La regola dei quattro occhi (ADR-033) ───────────────────────────────

    [Fact]
    public async Task ChiScriveUnTourNonLoApprova()
    {
        await using var services = BuildServices(attore: 111111);
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<TourSystemDbContext>();
        var publisher = scope.ServiceProvider.GetRequiredService<TourPublisher>();

        await using var tx = await db.Database.BeginTransactionAsync(Ct);
        var tour = await SeedAsync(db, scrittoDa: 111111);
        await publisher.SubmitForReviewAsync(tour.Id, Ct);

        var esito = await publisher.PublishAsync(tour.Id, null, Ct);

        Assert.False(esito.Done);
        Assert.Contains(esito.Problems, p =>
            p.Contains("non lo approva", StringComparison.Ordinal));

        db.ChangeTracker.Clear();
        var fermo = await db.Tours.SingleAsync(t => t.Id == tour.Id, Ct);
        Assert.Equal(TourStatuses.Review, fermo.Status);
        Assert.Null(fermo.ReviewedBy);

        await tx.RollbackAsync(Ct);
    }

    [Fact]
    public async Task UnAltroTourManagerLoApprova_eResta_scritto_chiEStato()
    {
        await using var services = BuildServices(attore: 222222);
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<TourSystemDbContext>();
        var publisher = scope.ServiceProvider.GetRequiredService<TourPublisher>();

        await using var tx = await db.Database.BeginTransactionAsync(Ct);
        var tour = await SeedAsync(db, scrittoDa: 111111);
        await publisher.SubmitForReviewAsync(tour.Id, Ct);

        var esito = await publisher.PublishAsync(tour.Id, null, Ct);
        Assert.True(esito.Done, string.Join("; ", esito.Problems));

        db.ChangeTracker.Clear();
        var pubblicato = await db.Tours.SingleAsync(t => t.Id == tour.Id, Ct);

        // Le due colonne che lo schema aveva e nessuno riempiva.
        Assert.Equal(222222, pubblicato.ReviewedBy);
        Assert.NotNull(pubblicato.ReviewedAt);
        Assert.NotEqual(pubblicato.CreatedBy, pubblicato.ReviewedBy);

        await tx.RollbackAsync(Ct);
    }

    [Fact]
    public async Task SenzaRevisioneNonSiPubblica_quandoServonoDueOcchi()
    {
        await using var services = BuildServices(attore: 222222);
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<TourSystemDbContext>();
        var publisher = scope.ServiceProvider.GetRequiredService<TourPublisher>();

        await using var tx = await db.Database.BeginTransactionAsync(Ct);

        // Anche scritto da un altro: senza il passaggio in revisione il secondo
        // paio di occhi non ha un momento in cui guardare.
        var tour = await SeedAsync(db, scrittoDa: 111111);

        var esito = await publisher.PublishAsync(tour.Id, null, Ct);

        Assert.False(esito.Done);
        Assert.Contains(esito.Problems, p =>
            p.Contains("in revisione", StringComparison.Ordinal));

        await tx.RollbackAsync(Ct);
    }

    [Fact]
    public async Task UnaDivisioneConUnSoloTourManagerPubblicaDaSola_eSiVede()
    {
        // Il caso per cui l'impostazione esiste: una divisione piccola, dove
        // pretendere un secondo approvatore non protegge nessuno e impedisce
        // soltanto di pubblicare.
        await using var services = BuildServices(autoapprovazione: true, attore: 111111);
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<TourSystemDbContext>();
        var publisher = scope.ServiceProvider.GetRequiredService<TourPublisher>();

        await using var tx = await db.Database.BeginTransactionAsync(Ct);
        var tour = await SeedAsync(db, scrittoDa: 111111);

        var esito = await publisher.PublishAsync(tour.Id, null, Ct);
        Assert.True(esito.Done, string.Join("; ", esito.Problems));

        db.ChangeTracker.Clear();
        var pubblicato = await db.Tours.SingleAsync(t => t.Id == tour.Id, Ct);

        Assert.Equal(TourStatuses.Published, pubblicato.Status);

        // L'autoapprovazione non si nasconde: le due colonne coincidono, e chi
        // legge il tour fra due anni lo vede senza dover cercare altrove.
        Assert.Equal(pubblicato.CreatedBy, pubblicato.ReviewedBy);

        await tx.RollbackAsync(Ct);
    }

    [Fact]
    public async Task TornandoInBozzaLApprovazioneDecade()
    {
        await using var services = BuildServices(attore: 222222);
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<TourSystemDbContext>();
        var publisher = scope.ServiceProvider.GetRequiredService<TourPublisher>();

        await using var tx = await db.Database.BeginTransactionAsync(Ct);
        var tour = await SeedAsync(db, scrittoDa: 111111);
        await publisher.SubmitForReviewAsync(tour.Id, Ct);
        await publisher.PublishAsync(tour.Id, DateTime.UtcNow.AddDays(30), Ct);

        db.ChangeTracker.Clear();
        Assert.Equal(222222, (await db.Tours.SingleAsync(t => t.Id == tour.Id, Ct)).ReviewedBy);

        Assert.True((await publisher.BackToDraftAsync(tour.Id, Ct)).Done);

        db.ChangeTracker.Clear();
        var tornato = await db.Tours.SingleAsync(t => t.Id == tour.Id, Ct);

        // Tenere l'approvazione sarebbe la firma di qualcuno sotto un testo che
        // puo' cambiare da adesso in poi.
        Assert.Null(tornato.ReviewedBy);
        Assert.Null(tornato.ReviewedAt);

        await tx.RollbackAsync(Ct);
    }
}
