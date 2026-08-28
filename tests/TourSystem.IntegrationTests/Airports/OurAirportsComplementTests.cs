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
/// Il paracadute. Le prove che contano sono due, e sono l'una il contrario
/// dell'altra: che riempia i buchi di IVAO, e che <b>non tocchi</b> ciò che
/// IVAO ha già detto.
/// </summary>
public sealed class OurAirportsComplementTests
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
    public async Task RiempieIBuchiDiIvaoSenzaToccareCioCheIvaoHaGiaDetto()
    {
        await using var services = BuildServices();
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<TourSystemDbContext>();
        var ivao = scope.ServiceProvider.GetRequiredService<AirportCatalogueSynchroniser>();
        var complemento = scope.ServiceProvider.GetRequiredService<OurAirportsComplement>();

        await using var tx = await db.Database.BeginTransactionAsync(Ct);

        // Com'e' messa la cache dopo IVAO: uno con lo IATA (che IVAO ha scritto
        // giusto) e uno senza (perche' IVAO lo aveva a quattro caratteri e il
        // filtro lo ha annullato), entrambi senza elevazione.
        await ivao.ImportAirportsAsync(
        [
            new Airport
            {
                Icao = "ZZZA", Iata = "ZAA", Name = "Nome IVAO", Country = "IT",
                Lat = 41.80, Lon = 12.25, ElevationFt = null, MagneticVariation = 3.0m,
                Source = AirportSources.Ivao, SyncedAt = Now,
            },
            new Airport
            {
                Icao = "ZZZB", Iata = null, Name = "Nome IVAO B", Country = "IT",
                Lat = 45.60, Lon = 9.70, ElevationFt = null, MagneticVariation = 2.0m,
                Source = AirportSources.Ivao, SyncedAt = Now,
            },
        ], Ct);

        var csv = AirportHeader + "\n"
            // ZZZA: OurAirports ha uno IATA diverso e coordinate diverse. Non deve vincere.
            + "1,\"ZZZA\",\"large_airport\",\"Nome OurAirports\",99.0,99.0,13,\"EU\",\"IT\",\"IT-62\",\"X\",\"yes\",\"ZZZA\",\"XXX\",,,,,\n"
            // ZZZB: qui lo IATA manca a IVAO, e il buco va riempito.
            + "2,\"ZZZB\",\"medium_airport\",\"Nome OurAirports B\",45.60,9.70,782,\"EU\",\"IT\",\"IT-25\",\"Y\",\"yes\",\"ZZZB\",\"ZBB\",,,,,\n"
            // ZZZQ: IVAO non lo conosce affatto.
            + "3,\"ZZZQ\",\"small_airport\",\"Sconosciuto a IVAO\",43.25,11.25,120,\"EU\",\"IT\",\"IT-52\",\"Z\",\"no\",\"ZZZQ\",\"ZQQ\",,,,,\n";

        var esito = await complemento.ApplyAsync(
            new StringReader(csv), new StringReader(RunwayHeader + "\n"), Now.AddHours(1), Ct);

        db.ChangeTracker.Clear();

        var a = await db.Airports.SingleAsync(x => x.Icao == "ZZZA", Ct);
        Assert.Equal("ZAA", a.Iata);              // IVAO vince: non sovrascritto
        Assert.Equal("Nome IVAO", a.Name);
        Assert.Equal(41.80, a.Lat, 2);            // le coordinate restano quelle di IVAO
        Assert.Equal(13, a.ElevationFt);          // ma il buco e' stato riempito
        Assert.Equal(AirportSources.Ivao, a.Source);

        var b = await db.Airports.SingleAsync(x => x.Icao == "ZZZB", Ct);
        Assert.Equal("ZBB", b.Iata);              // buco riempito
        Assert.Equal("Nome IVAO B", b.Name);
        Assert.Equal(AirportSources.Ivao, b.Source);

        var q = await db.Airports.SingleAsync(x => x.Icao == "ZZZQ", Ct);
        Assert.Equal(AirportSources.OurAirports, q.Source);   // IVAO non lo conosce, e si vede
        Assert.Equal("ZQQ", q.Iata);
        Assert.Equal(1, esito.AirportsAdded);

        await tx.RollbackAsync(Ct);
    }

    [Fact]
    public async Task LePisteArrivanoConLaPruaConvertitaInMagnetica()
    {
        await using var services = BuildServices();
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<TourSystemDbContext>();
        var ivao = scope.ServiceProvider.GetRequiredService<AirportCatalogueSynchroniser>();
        var complemento = scope.ServiceProvider.GetRequiredService<OurAirportsComplement>();

        await using var tx = await db.Database.BeginTransactionAsync(Ct);

        await ivao.ImportAirportsAsync(
        [
            new Airport
            {
                Icao = "ZZZA", Name = "Con piste IVAO", Country = "IT", Lat = 41.80, Lon = 12.25,
                MagneticVariation = 3.0m, Source = AirportSources.Ivao, SyncedAt = Now,
            },
            new Airport
            {
                Icao = "ZZZB", Name = "Senza piste", Country = "IT", Lat = 45.60, Lon = 9.70,
                MagneticVariation = 2.0m, Source = AirportSources.Ivao, SyncedAt = Now,
            },
        ], Ct);

        // ZZZA ha gia' le piste di IVAO: il complemento non deve toccarle.
        await ivao.ImportRunwaysAsync(
        [
            new Runway
            {
                Icao = "ZZZA", Ident = "16L", LatThreshold = 41.84, LonThreshold = 12.26,
                BearingMagneticDeg = 161.0m, LengthFt = 12802,
                Source = AirportSources.Ivao, SyncedAt = Now,
            },
        ], Ct);

        var piste = RunwayHeader + "\n"
            + "1,1,\"ZZZA\",12801,196,\"ASP\",1,0,\"16L\",1.0,1.0,13,999.0,0,\"34R\",2.0,2.0,10,999.0,0\n"
            + "2,2,\"ZZZB\",8012,148,\"ASP\",1,0,\"17\",45.4562,9.2767,353,175.0,0,\"35\",45.4343,9.2800,353,355.0,0\n";

        await complemento.ApplyAsync(
            new StringReader(AirportHeader + "\n"), new StringReader(piste), Now.AddHours(1), Ct);

        db.ChangeTracker.Clear();

        // ZZZA intatto: prua, lunghezza e fonte restano di IVAO.
        var ivaoRwy = await db.Runways.SingleAsync(r => r.Icao == "ZZZA", Ct);
        Assert.Equal(161.0m, ivaoRwy.BearingMagneticDeg);
        Assert.Equal(12802, ivaoRwy.LengthFt);
        Assert.Equal(AirportSources.Ivao, ivaoRwy.Source);

        // ZZZB coperto dal ripiego, con la prua VERA convertita in MAGNETICA:
        // 175 veri meno 2 di variazione est fanno 173 magnetici.
        var ripiego = await db.Runways
            .Where(r => r.Icao == "ZZZB").OrderBy(r => r.Ident).ToListAsync(Ct);
        Assert.Equal(["17", "35"], ripiego.Select(r => r.Ident));
        Assert.Equal(173.0m, ripiego[0].BearingMagneticDeg);
        Assert.Equal(353.0m, ripiego[1].BearingMagneticDeg);
        Assert.All(ripiego, r => Assert.Equal(AirportSources.OurAirports, r.Source));

        await tx.RollbackAsync(Ct);
    }

    [Theory]
    [InlineData(175.0, 2.0, 173.0)]      // variazione est: si sottrae
    [InlineData(10.0, -6.0, 16.0)]       // variazione ovest: si somma
    [InlineData(2.0, 5.0, 357.0)]        // si scavalca lo zero
    [InlineData(358.0, -5.0, 3.0)]       // e lo si scavalca anche dall'altra parte
    public void LaConversioneDaVeraAMagneticaGiraAttornoAlloZero(
        double vera, decimal variazione, decimal attesa)
    {
        Assert.Equal(attesa, OurAirportsParser.ToMagnetic(vera, variazione));
    }

    [Fact]
    public void SenzaVariazioneMagneticaLaPruaRestaNulla()
    {
        // Meglio nessun numero che un numero che significa un'altra cosa.
        Assert.Null(OurAirportsParser.ToMagnetic(175.0, null));
        Assert.Null(OurAirportsParser.ToMagnetic(null, 3.0m));
    }
}
