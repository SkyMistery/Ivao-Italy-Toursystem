using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TourSystem.Application.Airports;
using TourSystem.Application.Authorization;
using TourSystem.Infrastructure;
using TourSystem.Infrastructure.Airports;
using TourSystem.Infrastructure.Persistence;

namespace TourSystem.IntegrationTests.Airports;

/// <summary>
/// La scrittura in cache su MariaDB vera: l'upsert, e il fatto che le testate
/// di un aeroporto fuori catalogo vengano scartate invece di far fallire tutto
/// contro la chiave esterna.
/// </summary>
public sealed class AirportCacheImportTests
{
    private static readonly CancellationToken Ct = CancellationToken.None;
    private static readonly DateTime Now = new(2026, 8, 28, 12, 0, 0, DateTimeKind.Utc);

    private const string AirportHeader =
        "\"id\",\"ident\",\"type\",\"name\",\"latitude_deg\",\"longitude_deg\",\"elevation_ft\","
        + "\"continent\",\"iso_country\",\"iso_region\",\"municipality\",\"scheduled_service\","
        + "\"icao_code\",\"iata_code\",\"gps_code\",\"local_code\",\"home_link\",\"wikipedia_link\",\"keywords\"";

    private const string RunwayHeader =
        "\"id\",\"airport_ref\",\"airport_ident\",\"length_ft\",\"width_ft\",\"surface\",\"lighted\","
        + "\"closed\",\"le_ident\",\"le_latitude_deg\",\"le_longitude_deg\",\"le_elevation_ft\","
        + "\"le_heading_degT\",\"le_displaced_threshold_ft\",\"he_ident\",\"he_latitude_deg\","
        + "\"he_longitude_deg\",\"he_elevation_ft\",\"he_heading_degT\",\"he_displaced_threshold_ft\"";

    private static ServiceProvider BuildServices() =>
        new ServiceCollection()
            .AddLogging()
            .AddTourSystemPersistence(
                Environment.GetEnvironmentVariable("TOURSYSTEM_TEST_DB")
                ?? "Server=localhost;Port=3307;Database=toursystem;User Id=root;Password=dev",
                new DivisionOptions { Code = "ZX" },
                new AirportsOptions { SyncOnStartup = false })
            .BuildServiceProvider();

    [Fact]
    public async Task GliAeroportiEleTestateFinisconoInCache_eLeOrfaneSiScartano()
    {
        await using var services = BuildServices();
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<TourSystemDbContext>();
        var sync = scope.ServiceProvider.GetRequiredService<AirportCacheSynchroniser>();

        await using var tx = await db.Database.BeginTransactionAsync(Ct);

        var aeroporti = AirportHeader + "\n"
            + "1,\"ZZZA\",\"large_airport\",\"Prova Uno\",41.80,12.25,13,\"EU\",\"IT\",\"IT-62\",\"X\",\"yes\",\"ZZZA\",\"ZAA\",,,,,\n"
            + "2,\"ZZZB\",\"medium_airport\",\"Prova Due\",45.67,9.70,782,\"EU\",\"IT\",\"IT-25\",\"Y\",\"yes\",\"ZZZB\",,,,,,\n";

        var piste = RunwayHeader + "\n"
            + "1,1,\"ZZZA\",12841,197,\"ASP\",1,0,\"16L\",41.82,12.23,13,161.0,0,\"34R\",41.78,12.25,10,341.0,0\n"
            // ZZZC non e' in catalogo: la chiave esterna la rifiuterebbe.
            + "2,9,\"ZZZC\",8000,150,\"ASP\",1,0,\"07\",41.80,12.23,13,70.0,0,\"25\",41.81,12.25,13,250.0,0\n";

        var esito = await sync.ImportAsync(
            new StringReader(aeroporti), new StringReader(piste), Now, Ct);

        Assert.Equal(2, esito.Airports);
        Assert.Equal(2, esito.Runways);
        Assert.Equal(2, esito.RunwaysSkipped);   // le due testate di ZZZC

        var lirf = await db.Airports.SingleAsync(a => a.Icao == "ZZZA", Ct);
        Assert.Equal("Prova Uno", lirf.Name);
        Assert.Equal("ZAA", lirf.Iata);
        Assert.Equal(Now, lirf.SyncedAt);

        var testate = await db.Runways.Where(r => r.Icao == "ZZZA").OrderBy(r => r.Ident).ToListAsync(Ct);
        Assert.Equal(["16L", "34R"], testate.Select(t => t.Ident));
        Assert.Equal(161.0m, testate[0].HeadingDeg);

        await tx.RollbackAsync(Ct);
    }

    [Fact]
    public async Task UnSecondoAllineamentoAggiornaInvecediDuplicare()
    {
        await using var services = BuildServices();
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<TourSystemDbContext>();
        var sync = scope.ServiceProvider.GetRequiredService<AirportCacheSynchroniser>();

        await using var tx = await db.Database.BeginTransactionAsync(Ct);

        var prima = AirportHeader + "\n"
            + "1,\"ZZZA\",\"large_airport\",\"Nome vecchio\",41.80,12.25,13,\"EU\",\"IT\",\"IT-62\",\"X\",\"yes\",\"ZZZA\",,,,,,\n";
        var dopo = AirportHeader + "\n"
            + "1,\"ZZZA\",\"large_airport\",\"Nome nuovo\",41.81,12.26,20,\"EU\",\"IT\",\"IT-62\",\"X\",\"yes\",\"ZZZA\",\"ZAA\",,,,,\n";
        var nessunaPista = RunwayHeader + "\n";

        await sync.ImportAsync(new StringReader(prima), new StringReader(nessunaPista), Now, Ct);
        await sync.ImportAsync(
            new StringReader(dopo), new StringReader(nessunaPista), Now.AddDays(30), Ct);

        db.ChangeTracker.Clear();
        var aeroporto = Assert.Single(await db.Airports.Where(a => a.Icao == "ZZZA").ToListAsync(Ct));
        Assert.Equal("Nome nuovo", aeroporto.Name);
        Assert.Equal("ZAA", aeroporto.Iata);
        Assert.Equal(20, aeroporto.ElevationFt);
        Assert.Equal(Now.AddDays(30), aeroporto.SyncedAt);

        await tx.RollbackAsync(Ct);
    }
}
