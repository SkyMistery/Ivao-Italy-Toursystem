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
/// Il form di modifica della singola leg, dal lato che conta. §9.7.2 lo indica
/// come banco di prova: binding, validazione, <b>concorrenza ottimistica</b> e
/// salvataggio. Le prime due si vedono nel browser; le altre due si provano qui.
/// </summary>
public sealed class LegEditorTests
{
    private static readonly CancellationToken Ct = CancellationToken.None;

    private static ServiceProvider BuildServices() =>
        new ServiceCollection()
            .AddLogging()
            .AddTourSystemPersistence(
                Environment.GetEnvironmentVariable("TOURSYSTEM_TEST_DB")
                ?? "Server=localhost;Port=3307;Database=toursystem;User Id=root;Password=dev",
                new DivisionOptions { Code = "ZU" },
                new AirportsOptions { SyncOnStartup = false })
            .BuildServiceProvider();

    private static async Task<Leg> SeedAsync(TourSystemDbContext db, string status = TourStatuses.Draft)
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
            DivisionId = division.Id, Year = 2097, Name = "2097",
            Status = SeasonStatuses.Planning, CreatedAt = DateTime.UtcNow,
        };
        db.Seasons.Add(season);
        await db.SaveChangesAsync(Ct);

        var tour = new Tour
        {
            DivisionId = division.Id, SeasonId = season.Id, Slug = "prova",
            Name = "Tour di prova", Status = status,
            StartsOn = new DateOnly(2097, 1, 1), EndsOn = new DateOnly(2097, 12, 31),
        };
        db.Tours.Add(tour);
        await db.SaveChangesAsync(Ct);

        var leg = new Leg
        {
            TourId = tour.Id, LegNo = 1, Title = "Titolo iniziale",
            DepIcao = "LIME", ArrIcao = "LFLJ", DistanceNm = 130.1m, Points = 10,
        };
        db.Legs.Add(leg);
        await db.SaveChangesAsync(Ct);

        return leg;
    }

    [Fact]
    public async Task SalvareCambiaICampi_eRicalcolaLaDistanzaDaSe()
    {
        await using var services = BuildServices();
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<TourSystemDbContext>();
        var editor = scope.ServiceProvider.GetRequiredService<LegEditor>();

        await using var tx = await db.Database.BeginTransactionAsync(Ct);
        var leg = await SeedAsync(db);

        var model = await editor.LoadAsync(leg.Id, Ct);
        Assert.NotNull(model);
        Assert.Equal(130.1m, model.DistanceNm);

        // Cambia l'arrivo: le miglia devono seguire, senza che nessuno le scriva.
        model.ArrIcao = "LIRF";
        model.Title = "Titolo nuovo";

        Assert.Equal(LegSaveStatus.Saved, (await editor.SaveAsync(model, null, Ct)).Status);

        db.ChangeTracker.Clear();
        var salvata = await db.Legs.SingleAsync(l => l.Id == leg.Id, Ct);
        Assert.Equal("Titolo nuovo", salvata.Title);
        Assert.Equal("LIRF", salvata.ArrIcao);
        Assert.NotEqual(130.1m, salvata.DistanceNm);       // ricalcolata
        Assert.InRange(salvata.DistanceNm!.Value, 250m, 400m);

        await tx.RollbackAsync(Ct);
    }

    [Fact]
    public async Task DueModificheSullaStessaLeg_laSecondaFallisceInvecediSovrascrivere()
    {
        await using var services = BuildServices();
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<TourSystemDbContext>();
        var editor = scope.ServiceProvider.GetRequiredService<LegEditor>();

        await using var tx = await db.Database.BeginTransactionAsync(Ct);
        var leg = await SeedAsync(db);

        // Due persone aprono la stessa leg: due modelli con la stessa versione.
        var primo = await editor.LoadAsync(leg.Id, Ct);
        var secondo = await editor.LoadAsync(leg.Id, Ct);
        Assert.Equal(primo!.RowVersion, secondo!.RowVersion);

        primo.Title = "Scritto per primo";
        Assert.Equal(LegSaveStatus.Saved, (await editor.SaveAsync(primo, null, Ct)).Status);

        db.ChangeTracker.Clear();

        secondo.Title = "Scritto per secondo";
        var esito = await editor.SaveAsync(secondo, null, Ct);

        Assert.Equal(LegSaveStatus.Conflict, esito.Status);
        Assert.Contains(esito.Problems, p => p.Contains("Qualcun altro", StringComparison.Ordinal));

        // E soprattutto: la modifica del primo e' ancora li'.
        db.ChangeTracker.Clear();
        Assert.Equal("Scritto per primo", (await db.Legs.SingleAsync(l => l.Id == leg.Id, Ct)).Title);

        await tx.RollbackAsync(Ct);
    }

    [Fact]
    public async Task SuUnTourPubblicatoSenzaMotivoNonSiSalva()
    {
        await using var services = BuildServices();
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<TourSystemDbContext>();
        var editor = scope.ServiceProvider.GetRequiredService<LegEditor>();

        await using var tx = await db.Database.BeginTransactionAsync(Ct);
        var leg = await SeedAsync(db, TourStatuses.Published);

        var model = await editor.LoadAsync(leg.Id, Ct);
        model!.Title = "Cambiato di nascosto";

        var senza = await editor.SaveAsync(model, null, Ct);
        Assert.Equal(LegSaveStatus.Invalid, senza.Status);
        Assert.Contains(senza.Problems, p => p.Contains("vuole un motivo", StringComparison.Ordinal));

        var con = await editor.SaveAsync(model, "la pista 16L e' chiusa fino a marzo", Ct);
        Assert.Equal(LegSaveStatus.Saved, con.Status);

        // E il motivo e' scritto nella storia della leg (§5.2).
        db.ChangeTracker.Clear();
        var amendment = await db.LegAmendments.SingleAsync(a => a.LegId == leg.Id, Ct);
        Assert.Equal("la pista 16L e' chiusa fino a marzo", amendment.Reason);
        Assert.Contains("Titolo iniziale", amendment.BeforeJson, StringComparison.Ordinal);
        Assert.Contains("Cambiato di nascosto", amendment.AfterJson, StringComparison.Ordinal);

        await tx.RollbackAsync(Ct);
    }

    [Fact]
    public async Task InBozzaNonServeUnMotivo_eNonNasceNessunAmendment()
    {
        await using var services = BuildServices();
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<TourSystemDbContext>();
        var editor = scope.ServiceProvider.GetRequiredService<LegEditor>();

        await using var tx = await db.Database.BeginTransactionAsync(Ct);
        var leg = await SeedAsync(db);

        var model = await editor.LoadAsync(leg.Id, Ct);
        model!.Points = 20;

        Assert.Equal(LegSaveStatus.Saved, (await editor.SaveAsync(model, null, Ct)).Status);
        Assert.False(await db.LegAmendments.AnyAsync(a => a.LegId == leg.Id, Ct));

        await tx.RollbackAsync(Ct);
    }

    [Fact]
    public async Task UnAeroportoFuoriCatalogoNonPassa()
    {
        await using var services = BuildServices();
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<TourSystemDbContext>();
        var editor = scope.ServiceProvider.GetRequiredService<LegEditor>();

        await using var tx = await db.Database.BeginTransactionAsync(Ct);
        var leg = await SeedAsync(db);

        var model = await editor.LoadAsync(leg.Id, Ct);
        model!.ArrIcao = "ZZZZ";

        var esito = await editor.SaveAsync(model, null, Ct);

        Assert.Equal(LegSaveStatus.Invalid, esito.Status);
        Assert.Contains(esito.Problems, p => p.Contains("non è in catalogo", StringComparison.Ordinal));

        await tx.RollbackAsync(Ct);
    }

    [Fact]
    public async Task UnaFinestraFuoriDalPeriodoDelTourNonPassa()
    {
        await using var services = BuildServices();
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<TourSystemDbContext>();
        var editor = scope.ServiceProvider.GetRequiredService<LegEditor>();

        await using var tx = await db.Database.BeginTransactionAsync(Ct);
        var leg = await SeedAsync(db);

        var model = await editor.LoadAsync(leg.Id, Ct);
        model!.WindowFrom = new DateTime(2098, 1, 1, 0, 0, 0, DateTimeKind.Utc);

        var esito = await editor.SaveAsync(model, null, Ct);

        Assert.Equal(LegSaveStatus.Invalid, esito.Status);
        Assert.Contains(esito.Problems, p => p.Contains("esce dal periodo", StringComparison.Ordinal));

        await tx.RollbackAsync(Ct);
    }
}
