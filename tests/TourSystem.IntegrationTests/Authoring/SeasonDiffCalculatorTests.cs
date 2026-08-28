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
/// L'anteprima delle differenze su MariaDB vera. La prova che conta è la terza:
/// reimportare lo stesso file non deve cambiare niente — senza quella,
/// l'importazione non è ripetibile e nessuno la lancerà due volte.
/// </summary>
public sealed class SeasonDiffCalculatorTests
{
    private static readonly CancellationToken Ct = CancellationToken.None;
    private const short Anno = 2099;

    private static ServiceProvider BuildServices() =>
        new ServiceCollection()
            .AddLogging()
            .AddTourSystemPersistence(
                Environment.GetEnvironmentVariable("TOURSYSTEM_TEST_DB")
                ?? "Server=localhost;Port=3307;Database=toursystem;User Id=root;Password=dev",
                new DivisionOptions { Code = "ZW" },
                new AirportsOptions { SyncOnStartup = false })
            .BuildServiceProvider();

    private static PlannedTour Tour(string slug, string nome = "Nome") => new(
        new WorkbookLocation("Tour", 6), slug, null, TourKinds.Standalone, null, nome, null,
        new DateOnly(2099, 1, 1), new DateOnly(2099, 12, 31),
        "authored", "sequential", "linked", [], false, false, "all", null, null,
        7, "warn", 720, true, 168, null, [], false, 10, null, null, null);

    private static PlannedLeg Leg(string tour, int no, string? titolo = "Prima leg") => new(
        new WorkbookLocation("Leg", 6), tour, no, null, null, titolo,
        "LIME", "LFLJ", null, null, null, 10, [], [], 130.1m, null);

    private static SeasonPlan Piano(
        IEnumerable<PlannedTour>? tours = null, IEnumerable<PlannedLeg>? legs = null) =>
        new("ZW", Anno, "Stagione di prova",
            tours?.ToList() ?? [Tour("prova")],
            legs?.ToList() ?? [Leg("prova", 1)],
            []);

    /// <summary>Mette a terra la stagione descritta dal piano, come farebbe un import.</summary>
    private static async Task<int> SeedAsync(TourSystemDbContext db, SeasonPlan piano)
    {
        var division = new Division
        {
            Code = "ZW", Name = "Divisione di prova", Timezone = "UTC",
            SettingsJson = "{}", CreatedAt = DateTime.UtcNow,
        };
        db.Divisions.Add(division);
        await db.SaveChangesAsync(Ct);

        var season = new Season
        {
            DivisionId = division.Id, Year = piano.Year, Name = piano.Name,
            Status = SeasonStatuses.Planning, CreatedAt = DateTime.UtcNow,
        };
        db.Seasons.Add(season);
        await db.SaveChangesAsync(Ct);

        foreach (var pianificato in piano.Tours)
        {
            var tour = new Tour
            {
                DivisionId = division.Id, SeasonId = season.Id, Slug = pianificato.Slug,
                Name = pianificato.Name, Status = TourStatuses.Draft,
                StartsOn = pianificato.StartsOn, EndsOn = pianificato.EndsOn,
            };
            db.Tours.Add(tour);
            await db.SaveChangesAsync(Ct);

            foreach (var l in piano.Legs.Where(l => l.TourSlug == pianificato.Slug))
            {
                db.Legs.Add(new Leg
                {
                    TourId = tour.Id, LegNo = l.LegNo, Title = l.Title,
                    DepIcao = l.DepIcao, ArrIcao = l.ArrIcao, DistanceNm = l.DistanceNm,
                    Points = l.Points,
                });
            }
        }

        await db.SaveChangesAsync(Ct);
        return season.Id;
    }

    [Fact]
    public async Task SuUnaStagioneCheNonEsisteAncoraSiCreaTutto()
    {
        await using var services = BuildServices();
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<TourSystemDbContext>();
        var diff = scope.ServiceProvider.GetRequiredService<SeasonDiffCalculator>();

        await using var tx = await db.Database.BeginTransactionAsync(Ct);
        db.Divisions.Add(new Division
        {
            Code = "ZW", Name = "Divisione di prova", Timezone = "UTC",
            SettingsJson = "{}", CreatedAt = DateTime.UtcNow,
        });
        await db.SaveChangesAsync(Ct);

        var esito = await diff.CompareAsync(Piano(), Ct);

        Assert.False(esito.SeasonExists);
        Assert.Equal(2, esito.Created);      // un tour e una leg
        Assert.Equal(0, esito.Updated);
        Assert.False(esito.ChangesNothing);

        await tx.RollbackAsync(Ct);
    }

    [Fact]
    public async Task ReimportareLoStessoFileNonCambiaNiente()
    {
        await using var services = BuildServices();
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<TourSystemDbContext>();
        var diff = scope.ServiceProvider.GetRequiredService<SeasonDiffCalculator>();

        await using var tx = await db.Database.BeginTransactionAsync(Ct);
        var piano = Piano();
        await SeedAsync(db, piano);

        var esito = await diff.CompareAsync(piano, Ct);

        Assert.True(esito.SeasonExists);
        Assert.True(esito.ChangesNothing,
            "il secondo passaggio ha trovato differenze:\n  "
            + string.Join("\n  ", esito.Tours.SelectMany(t => t.Fields).Select(f => f.ToString()))
            + string.Join("\n  ", esito.Legs.SelectMany(l => l.Fields).Select(f => f.ToString())));
        Assert.Equal(2, esito.Unchanged);

        await tx.RollbackAsync(Ct);
    }

    [Fact]
    public async Task UnaModificaSiVedeCampoPerCampo()
    {
        await using var services = BuildServices();
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<TourSystemDbContext>();
        var diff = scope.ServiceProvider.GetRequiredService<SeasonDiffCalculator>();

        await using var tx = await db.Database.BeginTransactionAsync(Ct);
        await SeedAsync(db, Piano());

        var cambiato = Piano(
            tours: [Tour("prova", "Nome nuovo")],
            legs: [Leg("prova", 1, "Titolo nuovo")]);

        var esito = await diff.CompareAsync(cambiato, Ct);

        var tour = Assert.Single(esito.Tours);
        Assert.Equal(ChangeKind.Update, tour.Kind);
        Assert.Contains(tour.Fields, f => f is { Field: "name", Before: "Nome", After: "Nome nuovo" });

        var leg = Assert.Single(esito.Legs);
        Assert.Equal(ChangeKind.Update, leg.Kind);
        Assert.Contains(leg.Fields, f => f.Field == "title" && f.After == "Titolo nuovo");

        await tx.RollbackAsync(Ct);
    }

    [Fact]
    public async Task CioCheStaNelDatabaseENonNelFileSiDice_maNonSiCancella()
    {
        await using var services = BuildServices();
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<TourSystemDbContext>();
        var diff = scope.ServiceProvider.GetRequiredService<SeasonDiffCalculator>();

        await using var tx = await db.Database.BeginTransactionAsync(Ct);
        await SeedAsync(db, Piano(
            tours: [Tour("prova"), Tour("altro")],
            legs: [Leg("prova", 1), Leg("prova", 2), Leg("altro", 1)]));

        // Il file descrive solo un pezzo della stagione.
        var parziale = Piano(tours: [Tour("prova")], legs: [Leg("prova", 1)]);
        var esito = await diff.CompareAsync(parziale, Ct);

        Assert.Equal(3, esito.Missing);   // il tour 'altro', la sua leg, e la leg 2 di 'prova'
        Assert.Contains(esito.Tours, t => t.Kind == ChangeKind.Missing && t.Slug == "altro");
        Assert.Contains(esito.Legs, l => l.Kind == ChangeKind.Missing && l.LegNo == 2);

        await tx.RollbackAsync(Ct);
    }
}
