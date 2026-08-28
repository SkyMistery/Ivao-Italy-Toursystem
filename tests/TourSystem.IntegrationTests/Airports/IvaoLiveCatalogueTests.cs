using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TourSystem.Application.Airports;
using TourSystem.Application.Authorization;
using TourSystem.Infrastructure;
using TourSystem.Infrastructure.Airports;
using TourSystem.Domain.Entities;
using TourSystem.Infrastructure.Ivao;
using TourSystem.Infrastructure.Persistence;

namespace TourSystem.IntegrationTests.Airports;

/// <summary>
/// Il percorso vero, contro l'API IVAO. <b>Si salta da solo</b> se in ambiente
/// non ci sono le credenziali: la suite non deve dipendere dalla rete né da un
/// segreto, ma il giorno che qualcosa cambia da quella parte questo test è il
/// posto dove accorgersene.
/// <code>
/// $env:TOURSYSTEM_IVAO_CLIENT_ID = "..."
/// $env:TOURSYSTEM_IVAO_CLIENT_SECRET = "..."
/// dotnet test --filter FullyQualifiedName~IvaoLiveCatalogueTests
/// </code>
/// </summary>
public sealed class IvaoLiveCatalogueTests
{
    private static readonly CancellationToken Ct = CancellationToken.None;

    private static readonly string? ClientId =
        Environment.GetEnvironmentVariable("TOURSYSTEM_IVAO_CLIENT_ID");

    private static readonly string? ClientSecret =
        Environment.GetEnvironmentVariable("TOURSYSTEM_IVAO_CLIENT_SECRET");

    private static bool Configurato =>
        !string.IsNullOrWhiteSpace(ClientId) && !string.IsNullOrWhiteSpace(ClientSecret);

    private static ServiceProvider BuildServices() =>
        new ServiceCollection()
            .AddLogging()
            .AddTourSystemPersistence(
                Environment.GetEnvironmentVariable("TOURSYSTEM_TEST_DB")
                ?? "Server=localhost;Port=3307;Database=toursystem;User Id=root;Password=dev",
                new DivisionOptions { Code = "ZX" },
                new AirportsOptions { SyncOnStartup = false },
                new IvaoApiOptions { ClientId = ClientId!, ClientSecret = ClientSecret! })
            .BuildServiceProvider();

    [Fact]
    public async Task IlCatalogoArrivaInUnaRichiestaEContieneGliAeroportiVeri()
    {
        if (!Configurato)
        {
            return;
        }

        await using var services = BuildServices();
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<TourSystemDbContext>();
        var sync = scope.ServiceProvider.GetRequiredService<AirportCatalogueSynchroniser>();

        var scritti = await sync.SynchroniseAirportsAsync(Ct);

        Assert.True(scritti > 20_000, $"attesi oltre 20.000 aeroporti, ne sono arrivati {scritti}");

        var lirf = await db.Airports.SingleAsync(a => a.Icao == "LIRF", Ct);
        Assert.Equal("FCO", lirf.Iata);
        Assert.Equal("IT", lirf.Country);
        Assert.NotNull(lirf.MagneticVariation);
        Assert.Equal("LIRR", lirf.CenterId);
    }

    [Fact]
    public async Task LePisteSiChiedonoSoloPerGliAeroportiCheServono()
    {
        if (!Configurato)
        {
            return;
        }

        await using var services = BuildServices();
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<TourSystemDbContext>();
        var sync = scope.ServiceProvider.GetRequiredService<AirportCatalogueSynchroniser>();

        // Il catalogo dev'esserci: questo test non dipende dall'ordine di
        // esecuzione degli altri.
        await sync.SynchroniseAirportsAsync(Ct);

        // 'ZZZZ' non esiste in catalogo: non deve nemmeno essere chiesto.
        var scritte = await sync.EnsureRunwaysAsync(["LIRF", "LIML", "ZZZZ"], Ct);
        Assert.True(scritte >= 6, $"attese almeno sei testate, ne sono arrivate {scritte}");

        var fiumicino = await db.Runways.Where(r => r.Icao == "LIRF").ToListAsync(Ct);
        Assert.Contains(fiumicino, r => r.Ident == "16L");
        Assert.All(fiumicino, r => Assert.InRange(r.BearingMagneticDeg ?? -1, 0m, 360m));
        Assert.Empty(await db.Runways.Where(r => r.Icao == "ZZZZ").ToListAsync(Ct));

        // Richiamata subito, non richiede nulla: sono ancora fresche.
        Assert.Equal(0, await sync.EnsureRunwaysAsync(["LIRF", "LIML"], Ct));
    }

    [Fact]
    public async Task IlParacaduteAggiungeCioCheIvaoNonHa()
    {
        if (!Configurato)
        {
            return;
        }

        await using var services = BuildServices();
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<TourSystemDbContext>();
        var sync = scope.ServiceProvider.GetRequiredService<AirportCatalogueSynchroniser>();
        var complemento = scope.ServiceProvider.GetRequiredService<OurAirportsComplement>();

        await sync.SynchroniseAirportsAsync(Ct);
        var esito = await complemento.ComplementAsync(Ct);

        // OurAirports conosce aeroporti che IVAO non ha: e' il motivo del paracadute.
        Assert.True(esito.AirportsAdded > 500,
            $"attesi oltre 500 aeroporti sconosciuti a IVAO, ne sono arrivati {esito.AirportsAdded}");
        Assert.True(esito.RunwaysAdded > 10_000,
            $"attese oltre 10.000 testate di ripiego, ne sono arrivate {esito.RunwaysAdded}");

        // E le righe di IVAO non devono essere state toccate.
        var lirf = await db.Airports.SingleAsync(a => a.Icao == "LIRF", Ct);
        Assert.Equal(AirportSources.Ivao, lirf.Source);
        Assert.Equal("FCO", lirf.Iata);
    }
}
