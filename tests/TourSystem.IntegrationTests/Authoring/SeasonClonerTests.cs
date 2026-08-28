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
/// La clonazione della stagione: il motivo per cui F1 esiste. Le prove che
/// contano riguardano tutte <b>cosa non viene copiato</b> — il ruleset, le leg
/// ritirate, lo stato di pubblicazione — perché è lì che una clonazione
/// distratta fa danni silenziosi.
/// </summary>
public sealed class SeasonClonerTests
{
    private static readonly CancellationToken Ct = CancellationToken.None;

    private static ServiceProvider BuildServices() =>
        new ServiceCollection()
            .AddLogging()
            .AddTourSystemPersistence(
                Environment.GetEnvironmentVariable("TOURSYSTEM_TEST_DB")
                ?? "Server=localhost;Port=3307;Database=toursystem;User Id=root;Password=dev",
                new DivisionOptions { Code = "ZT" },
                new AirportsOptions { SyncOnStartup = false })
            .BuildServiceProvider();

    private sealed record Semi(int DivisionId, int SeasonId, Tour Tour, Leg Attiva, Leg Ritirata, int RulesetId);

    private static async Task<Semi> SeedAsync(TourSystemDbContext db)
    {
        var division = new Division
        {
            Code = "ZT", Name = "Divisione di prova", Timezone = "UTC",
            SettingsJson = "{}", CreatedAt = DateTime.UtcNow,
        };
        db.Divisions.Add(division);
        await db.SaveChangesAsync(Ct);

        var ruleset = new Ruleset
        {
            DivisionId = division.Id, Name = "Regolamento di prova", Scope = "division",
        };
        db.Rulesets.Add(ruleset);

        var season = new Season
        {
            DivisionId = division.Id, Year = 2096, Name = "2096",
            Status = SeasonStatuses.Published, CreatedAt = DateTime.UtcNow,
        };
        db.Seasons.Add(season);
        await db.SaveChangesAsync(Ct);

        var tour = new Tour
        {
            DivisionId = division.Id, SeasonId = season.Id, Slug = "dangerous",
            Name = "Dangerous 2096", Status = TourStatuses.Published,
            StartsOn = new DateOnly(2096, 1, 1), EndsOn = new DateOnly(2096, 12, 31),
            RulesetId = ruleset.Id,
            PublishedAt = DateTime.UtcNow, PublishedBy = 1,
        };
        db.Tours.Add(tour);
        await db.SaveChangesAsync(Ct);

        db.TourHubs.Add(new TourHub { TourId = tour.Id, Icao = "LIME" });
        db.TourDefaultFleets.Add(new TourDefaultFleet { TourId = tour.Id, IcaoType = "DH8D" });
        db.TourTranslations.Add(new TourTranslation
        {
            TourId = tour.Id, Lang = "en", Subtitle = "Twelve hard airports",
            UpdatedAt = DateTime.UtcNow,
        });

        var attiva = new Leg
        {
            TourId = tour.Id, LegNo = 1, Title = "Gennaio",
            DepIcao = "LIME", ArrIcao = "LFLJ", DistanceNm = 130.1m, Points = 10,
            WindowFrom = new DateTime(2096, 1, 1, 0, 0, 0, DateTimeKind.Utc),
            WindowTo = new DateTime(2096, 1, 31, 23, 59, 0, DateTimeKind.Utc),
        };
        var ritirata = new Leg
        {
            TourId = tour.Id, LegNo = 2, Title = "Ritirata a suo tempo",
            DepIcao = "LIME", ArrIcao = "LIRF", DistanceNm = 250m, Points = 10,
            IsActive = false,
        };
        db.Legs.AddRange(attiva, ritirata);
        await db.SaveChangesAsync(Ct);

        db.LegManoeuvres.Add(new LegManoeuvre
        {
            LegId = attiva.Id, Seq = 1, Type = ManoeuvreTypes.TouchAndGo, Severity = "warning",
        });
        await db.SaveChangesAsync(Ct);

        return new Semi(division.Id, season.Id, tour, attiva, ritirata, ruleset.Id);
    }

    [Fact]
    public async Task LaStagioneNuovaNasceInBozza_conLeDateSpostateDiUnAnno()
    {
        await using var services = BuildServices();
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<TourSystemDbContext>();
        var cloner = scope.ServiceProvider.GetRequiredService<SeasonCloner>();

        await using var tx = await db.Database.BeginTransactionAsync(Ct);
        var semi = await SeedAsync(db);

        var esito = await cloner.CloneAsync(2096, 2097, Ct);

        Assert.Equal(1, esito.ToursCloned);
        Assert.Equal(1, esito.LegsCloned);

        db.ChangeTracker.Clear();
        var nuova = await db.Seasons.SingleAsync(s => s.Year == 2097 && s.DivisionId == semi.DivisionId, Ct);
        Assert.Equal(SeasonStatuses.Planning, nuova.Status);

        var copia = await db.Tours.SingleAsync(t => t.SeasonId == nuova.Id, Ct);
        Assert.Equal("dangerous", copia.Slug);                  // lo slug si riusa fra stagioni
        Assert.Equal(TourStatuses.Draft, copia.Status);         // materiale da lavorare
        Assert.Null(copia.PublishedAt);
        Assert.Equal(new DateOnly(2097, 1, 1), copia.StartsOn);
        Assert.Equal(new DateOnly(2097, 12, 31), copia.EndsOn);
        Assert.Equal(semi.Tour.Id, copia.ClonedFromTourId);     // si sa da dove viene

        var leg = await db.Legs.SingleAsync(l => l.TourId == copia.Id, Ct);
        Assert.Equal(2097, leg.WindowFrom!.Value.Year);
        Assert.Equal(130.1m, leg.DistanceNm);

        await tx.RollbackAsync(Ct);
    }

    [Fact]
    public async Task IlRulesetSiPunta_nonSiCopia()
    {
        await using var services = BuildServices();
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<TourSystemDbContext>();
        var cloner = scope.ServiceProvider.GetRequiredService<SeasonCloner>();

        await using var tx = await db.Database.BeginTransactionAsync(Ct);
        var semi = await SeedAsync(db);
        var rulesetPrima = await db.Rulesets.CountAsync(r => r.DivisionId == semi.DivisionId, Ct);

        await cloner.CloneAsync(2096, 2097, Ct);

        db.ChangeTracker.Clear();

        // §7.1.1: i tour cambiano ogni anno, le regole no. Duplicarle
        // significherebbe correggere una tolleranza in dodici posti.
        Assert.Equal(rulesetPrima, await db.Rulesets.CountAsync(r => r.DivisionId == semi.DivisionId, Ct));

        var copia = await db.Tours.SingleAsync(t => t.Slug == "dangerous" && t.Id != semi.Tour.Id, Ct);
        Assert.Equal(semi.RulesetId, copia.RulesetId);
        Assert.Null(copia.PinnedRulesetVersionId);   // segue la corrente, non nasce congelata

        await tx.RollbackAsync(Ct);
    }

    [Fact]
    public async Task LeLegRitirateRestanoIndietro()
    {
        await using var services = BuildServices();
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<TourSystemDbContext>();
        var cloner = scope.ServiceProvider.GetRequiredService<SeasonCloner>();

        await using var tx = await db.Database.BeginTransactionAsync(Ct);
        var semi = await SeedAsync(db);

        var esito = await cloner.CloneAsync(2096, 2097, Ct);

        // Qualcuno l'aveva tolta per un motivo: farla riapparire sarebbe
        // annullare quella decisione senza dirlo a nessuno.
        Assert.Equal(1, esito.RetiredLegsLeftBehind);

        db.ChangeTracker.Clear();
        var copia = await db.Tours.SingleAsync(t => t.Slug == "dangerous" && t.Id != semi.Tour.Id, Ct);
        var legs = await db.Legs.Where(l => l.TourId == copia.Id).ToListAsync(Ct);

        Assert.Equal([1], legs.Select(l => l.LegNo));
        Assert.All(legs, l => Assert.True(l.IsActive));

        await tx.RollbackAsync(Ct);
    }

    [Fact]
    public async Task HubFlottaTestiEManovreSeguonoIlTour()
    {
        await using var services = BuildServices();
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<TourSystemDbContext>();
        var cloner = scope.ServiceProvider.GetRequiredService<SeasonCloner>();

        await using var tx = await db.Database.BeginTransactionAsync(Ct);
        var semi = await SeedAsync(db);

        await cloner.CloneAsync(2096, 2097, Ct);
        db.ChangeTracker.Clear();

        var copia = await db.Tours.SingleAsync(t => t.Slug == "dangerous" && t.Id != semi.Tour.Id, Ct);

        Assert.Equal(["LIME"], await db.TourHubs.Where(h => h.TourId == copia.Id)
            .Select(h => h.Icao).ToListAsync(Ct));
        Assert.Equal(["DH8D"], await db.TourDefaultFleets.Where(f => f.TourId == copia.Id)
            .Select(f => f.IcaoType).ToListAsync(Ct));

        // Senza i testi la stagione nuova nascerebbe muta, e per pubblicarla
        // servirebbe riscrivere tutto da capo in due lingue.
        var testo = await db.TourTranslations.SingleAsync(t => t.TourId == copia.Id, Ct);
        Assert.Equal("Twelve hard airports", testo.Subtitle);

        var leg = await db.Legs.SingleAsync(l => l.TourId == copia.Id, Ct);
        var manovra = await db.LegManoeuvres.SingleAsync(m => m.LegId == leg.Id, Ct);
        Assert.Equal(ManoeuvreTypes.TouchAndGo, manovra.Type);

        await tx.RollbackAsync(Ct);
    }

    [Fact]
    public async Task ClonareDueVolteNonRaddoppiaNiente()
    {
        await using var services = BuildServices();
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<TourSystemDbContext>();
        var cloner = scope.ServiceProvider.GetRequiredService<SeasonCloner>();

        await using var tx = await db.Database.BeginTransactionAsync(Ct);
        await SeedAsync(db);

        await cloner.CloneAsync(2096, 2097, Ct);
        db.ChangeTracker.Clear();
        var secondo = await cloner.CloneAsync(2096, 2097, Ct);

        Assert.Equal(0, secondo.ToursCloned);
        Assert.Equal(1, secondo.ToursSkipped);
        Assert.Contains(secondo.Notes, n => n.Contains("lasciato com'è", StringComparison.Ordinal));

        db.ChangeTracker.Clear();
        var nuova = await db.Seasons.SingleAsync(s => s.Year == 2097, Ct);
        Assert.Equal(1, await db.Tours.CountAsync(t => t.SeasonId == nuova.Id, Ct));

        await tx.RollbackAsync(Ct);
    }

    [Fact]
    public async Task UnaStagioneNonSiClonaSuSeStessa()
    {
        await using var services = BuildServices();
        await using var scope = services.CreateAsyncScope();
        var cloner = scope.ServiceProvider.GetRequiredService<SeasonCloner>();

        await Assert.ThrowsAsync<ArgumentException>(() => cloner.CloneAsync(2096, 2096, Ct));
    }
}
