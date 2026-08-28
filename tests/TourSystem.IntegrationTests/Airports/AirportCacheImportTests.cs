using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TourSystem.Application.Airports;
using TourSystem.Application.Authorization;
using TourSystem.Domain.Entities;
using TourSystem.Infrastructure;
using TourSystem.Infrastructure.Airports;
using TourSystem.Infrastructure.Persistence;

namespace TourSystem.IntegrationTests.Airports;

/// <summary>
/// La scrittura in cache su MariaDB vera: l'upsert dei nuovi campi e il fatto
/// che le testate di un aeroporto fuori catalogo vengano rifiutate dalla chiave
/// esterna, come deve essere.
/// </summary>
public sealed class AirportCacheImportTests
{
    private static readonly CancellationToken Ct = CancellationToken.None;
    private static readonly DateTime Now = new(2026, 8, 28, 12, 0, 0, DateTimeKind.Utc);

    private static ServiceProvider BuildServices() =>
        new ServiceCollection()
            .AddLogging()
            .AddTourSystemPersistence(
                Environment.GetEnvironmentVariable("TOURSYSTEM_TEST_DB")
                ?? "Server=localhost;Port=3307;Database=toursystem;User Id=root;Password=dev",
                new DivisionOptions { Code = "ZX" },
                new AirportsOptions { SyncOnStartup = false })
            .BuildServiceProvider();

    private static Airport Aeroporto(string icao, string? iata = null) => new()
    {
        Icao = icao,
        Iata = iata,
        Name = "Prova " + icao,
        Country = "IT",
        Lat = 41.80,
        Lon = 12.25,
        ElevationFt = 13,
        MagneticVariation = 3.0m,
        TransitionAltitude = 6000,
        CenterId = "LIRR",
        IsMilitary = false,
        IsActive = true,
        SyncedAt = Now,
    };

    [Fact]
    public async Task GliAeroportiEleTestateFinisconoInCacheConITuttiNuoviCampi()
    {
        await using var services = BuildServices();
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<TourSystemDbContext>();
        var sync = scope.ServiceProvider.GetRequiredService<AirportCatalogueSynchroniser>();

        await using var tx = await db.Database.BeginTransactionAsync(Ct);

        var scritti = await sync.ImportAirportsAsync(
            [Aeroporto("ZZZA", "ZAA"), Aeroporto("ZZZB")], Ct);
        Assert.Equal(2, scritti);

        var testate = await sync.ImportRunwaysAsync(
        [
            new Runway
            {
                Icao = "ZZZA", Ident = "16L", LatThreshold = 41.84, LonThreshold = 12.26,
                BearingMagneticDeg = 161.0m, LengthFt = 12802, WidthFt = 60,
                ElevationFt = 14, SyncedAt = Now,
            },
            new Runway
            {
                Icao = "ZZZA", Ident = "34R", LatThreshold = 41.81, LonThreshold = 12.27,
                BearingMagneticDeg = 341.0m, LengthFt = 12802, WidthFt = 60,
                ElevationFt = 6, SyncedAt = Now,
            },
        ], Ct);
        Assert.Equal(2, testate);

        db.ChangeTracker.Clear();
        var aeroporto = await db.Airports.SingleAsync(a => a.Icao == "ZZZA", Ct);
        Assert.Equal("ZAA", aeroporto.Iata);
        Assert.Equal(3.0m, aeroporto.MagneticVariation);
        Assert.Equal(6000, aeroporto.TransitionAltitude);
        Assert.Equal("LIRR", aeroporto.CenterId);
        Assert.True(aeroporto.IsActive);

        var pista = await db.Runways.SingleAsync(r => r.Icao == "ZZZA" && r.Ident == "16L", Ct);
        Assert.Equal(161.0m, pista.BearingMagneticDeg);
        Assert.Equal(60, pista.WidthFt);

        await tx.RollbackAsync(Ct);
    }

    [Fact]
    public async Task LeTestateDiUnAeroportoFuoriCatalogoLeRifiutaIlServer()
    {
        await using var services = BuildServices();
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<TourSystemDbContext>();
        var sync = scope.ServiceProvider.GetRequiredService<AirportCatalogueSynchroniser>();

        await using var tx = await db.Database.BeginTransactionAsync(Ct);

        // ZZZC non e' in catalogo: la chiave esterna deve fermarla. E' il motivo
        // per cui EnsureRunwaysAsync chiede solo gli aeroporti che conosce.
        await Assert.ThrowsAnyAsync<Exception>(() => sync.ImportRunwaysAsync(
        [
            new Runway
            {
                Icao = "ZZZC", Ident = "07", LatThreshold = 41.80, LonThreshold = 12.23,
                BearingMagneticDeg = 70.0m, SyncedAt = Now,
            },
        ], Ct));

        await tx.RollbackAsync(Ct);
    }

    [Fact]
    public async Task UnSecondoAllineamentoAggiornaInvecediDuplicare()
    {
        await using var services = BuildServices();
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<TourSystemDbContext>();
        var sync = scope.ServiceProvider.GetRequiredService<AirportCatalogueSynchroniser>();

        await using var tx = await db.Database.BeginTransactionAsync(Ct);

        await sync.ImportAirportsAsync([Aeroporto("ZZZA")], Ct);

        var aggiornato = Aeroporto("ZZZA", "ZAA");
        aggiornato.Name = "Nome nuovo";
        aggiornato.SyncedAt = Now.AddDays(30);
        await sync.ImportAirportsAsync([aggiornato], Ct);

        db.ChangeTracker.Clear();
        var righe = await db.Airports.Where(a => a.Icao == "ZZZA").ToListAsync(Ct);
        var aeroporto = Assert.Single(righe);
        Assert.Equal("Nome nuovo", aeroporto.Name);
        Assert.Equal("ZAA", aeroporto.Iata);
        Assert.Equal(Now.AddDays(30), aeroporto.SyncedAt);

        await tx.RollbackAsync(Ct);
    }
}
