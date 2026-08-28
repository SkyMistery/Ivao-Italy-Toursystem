using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TourSystem.Application.Airports;
using TourSystem.Application.Authorization;
using TourSystem.Domain.Entities;
using TourSystem.Domain.Entities.Authoring;
using TourSystem.Infrastructure;
using TourSystem.Infrastructure.Authoring;
using TourSystem.Infrastructure.Persistence;

namespace TourSystem.IntegrationTests.Authoring;

/// <summary>
/// I testi di un tour. Non è un editor qualsiasi: è ciò che decide se un tour si
/// può pubblicare (senza l'inglese il fallback cade nel vuoto, §11bis regola 7),
/// e <c>rules_html</c> è <b>il regolamento su cui il pilota viene giudicato</b>.
/// <para>
/// La classe promette che il testo è «versionato», perché chi è stato giudicato
/// in base alla versione precedente ha diritto che quella resti distinguibile.
/// Era una promessa senza prove: questi test la rendono verificabile.
/// </para>
/// </summary>
public sealed class TourTextEditorTests
{
    private static readonly CancellationToken Ct = CancellationToken.None;

    private static ServiceProvider BuildServices() =>
        new ServiceCollection()
            .AddLogging()
            .AddTourSystemPersistence(
                Environment.GetEnvironmentVariable("TOURSYSTEM_TEST_DB")
                ?? "Server=localhost;Port=3307;Database=toursystem;User Id=root;Password=dev",
                new DivisionOptions { Code = "ZT", Languages = ["it"] },
                new AirportsOptions { SyncOnStartup = false })
            .BuildServiceProvider();

    private static async Task<Tour> SeedAsync(TourSystemDbContext db)
    {
        var division = new Division
        {
            Code = "ZT", Name = "Divisione di prova", Timezone = "UTC",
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

        var tour = new Tour
        {
            DivisionId = division.Id, SeasonId = season.Id, Slug = "testi",
            Name = "Tour di prova", Status = TourStatuses.Draft,
            StartsOn = new DateOnly(2094, 1, 1), EndsOn = new DateOnly(2094, 12, 31),
        };
        db.Tours.Add(tour);
        await db.SaveChangesAsync(Ct);
        return tour;
    }

    [Fact]
    public async Task IlPrimoSalvataggioELaVersione1_eOgniModificaNeFaUnAltra()
    {
        await using var services = BuildServices();
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<TourSystemDbContext>();
        var editor = scope.ServiceProvider.GetRequiredService<TourTextEditor>();

        await using var tx = await db.Database.BeginTransactionAsync(Ct);
        var tour = await SeedAsync(db);

        await editor.SaveAsync(
            tour.Id, new TourText("en", "First", "<p>Twelve hard airports</p>", "<p>Land on all of them</p>"), Ct);

        db.ChangeTracker.Clear();
        var prima = await db.TourTranslations.SingleAsync(t => t.TourId == tour.Id && t.Lang == "en", Ct);
        Assert.Equal(1, prima.Version);

        await editor.SaveAsync(
            tour.Id, new TourText("en", "First", "<p>Twelve hard airports</p>", "<p>Land on all of them, twice</p>"), Ct);

        db.ChangeTracker.Clear();
        var dopo = await db.TourTranslations.SingleAsync(t => t.TourId == tour.Id && t.Lang == "en", Ct);

        // La versione e' la sola traccia che il regolamento e' cambiato: senza,
        // «in base a quale testo sono stato giudicato» non ha risposta.
        Assert.Equal(2, dopo.Version);
        Assert.Contains("twice", dopo.RulesHtml!, StringComparison.Ordinal);

        await tx.RollbackAsync(Ct);
    }

    [Fact]
    public async Task LeLingueNonSiPestanoIPiedi()
    {
        await using var services = BuildServices();
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<TourSystemDbContext>();
        var editor = scope.ServiceProvider.GetRequiredService<TourTextEditor>();

        await using var tx = await db.Database.BeginTransactionAsync(Ct);
        var tour = await SeedAsync(db);

        await editor.SaveAsync(tour.Id, new TourText("en", null, "<p>English</p>", null), Ct);
        await editor.SaveAsync(tour.Id, new TourText("it", null, "<p>Italiano</p>", null), Ct);
        await editor.SaveAsync(tour.Id, new TourText("en", null, "<p>English, again</p>", null), Ct);

        db.ChangeTracker.Clear();
        var testi = await editor.LoadAsync(tour.Id, Ct);

        Assert.Equal(2, testi.Count);
        Assert.Equal(["en", "it"], testi.Select(t => t.Lang));
        Assert.Contains("again", testi[0].DescriptionHtml!, StringComparison.Ordinal);
        Assert.Equal("<p>Italiano</p>", testi[1].DescriptionHtml);

        // L'italiano non e' stato ritoccato dai due salvataggi dell'inglese.
        var italiano = await db.TourTranslations.SingleAsync(t => t.TourId == tour.Id && t.Lang == "it", Ct);
        Assert.Equal(1, italiano.Version);

        await tx.RollbackAsync(Ct);
    }

    [Fact]
    public async Task UnCampoDiSoliSpaziEUnCampoVuoto_nonUnaStringaDiSpazi()
    {
        await using var services = BuildServices();
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<TourSystemDbContext>();
        var editor = scope.ServiceProvider.GetRequiredService<TourTextEditor>();

        await using var tx = await db.Database.BeginTransactionAsync(Ct);
        var tour = await SeedAsync(db);

        await editor.SaveAsync(tour.Id, new TourText("en", "   ", "  <p>Vero</p>  ", ""), Ct);

        db.ChangeTracker.Clear();
        var riga = await db.TourTranslations.SingleAsync(t => t.TourId == tour.Id, Ct);

        // Conta: TourPublicationChecker blocca su IsNullOrWhiteSpace, quindi una
        // descrizione di soli spazi e una assente devono essere la stessa cosa.
        Assert.Null(riga.Subtitle);
        Assert.Null(riga.RulesHtml);
        Assert.Equal("<p>Vero</p>", riga.DescriptionHtml);

        await tx.RollbackAsync(Ct);
    }

    [Fact]
    public async Task IlSalvataggioLasciaUnaRigaDiAudit()
    {
        await using var services = BuildServices();
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<TourSystemDbContext>();
        var editor = scope.ServiceProvider.GetRequiredService<TourTextEditor>();

        await using var tx = await db.Database.BeginTransactionAsync(Ct);
        var tour = await SeedAsync(db);

        await editor.SaveAsync(tour.Id, new TourText("en", null, "<p>Vero</p>", null), Ct);

        db.ChangeTracker.Clear();
        var righe = await db.AuditEntries
            .Where(a => a.Entity == "tour_translation" && a.EntityId == tour.Id)
            .ToListAsync(Ct);

        // Il regolamento di un tour e' la cosa su cui si contesta un rigetto:
        // che cambi senza lasciare traccia non e' accettabile.
        Assert.Single(righe);

        await tx.RollbackAsync(Ct);
    }
}
