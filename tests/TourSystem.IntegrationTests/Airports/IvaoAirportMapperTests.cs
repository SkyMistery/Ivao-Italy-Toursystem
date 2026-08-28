using System.Text.Json;
using TourSystem.Infrastructure.Airports;

namespace TourSystem.IntegrationTests.Airports;

/// <summary>
/// La traduzione delle risposte IVAO. Le righe di esempio sono copiate dalle
/// risposte vere del 28/08/2026, non inventate.
/// </summary>
public sealed class IvaoAirportMapperTests
{
    private static readonly DateTime Now = new(2026, 8, 28, 12, 0, 0, DateTimeKind.Utc);

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private static List<IvaoAirportDto> Airports(string json) =>
        JsonSerializer.Deserialize<List<IvaoAirportDto>>(json, Json)!;

    private static List<IvaoRunwayDto> Runways(string json) =>
        JsonSerializer.Deserialize<List<IvaoRunwayDto>>(json, Json)!;

    [Fact]
    public void UnAeroportoVeroPortaAncheIDatiCheOurAirportsNonAveva()
    {
        var dto = Airports("""
            [{"military":false,"icao":"LIRF","iata":"FCO","faaCode":null,"name":"Roma Fiumicino",
              "state":"Italy","countryId":"IT","city":"Roma Fiumicino","centerId":"LIRR",
              "latitude":41.8002777778,"longitude":12.2388888889,"elevation":14,"magnetic":3,
              "transitionAltitude":6000,"transitionLevel":null,"timeZone":"01:00","status":true}]
            """);

        var aeroporto = Assert.Single(IvaoAirportMapper.ToAirports(dto, Now));

        Assert.Equal("LIRF", aeroporto.Icao);
        Assert.Equal("FCO", aeroporto.Iata);
        Assert.Equal("IT", aeroporto.Country);
        Assert.Equal(3.0m, aeroporto.MagneticVariation);
        Assert.Equal(6000, aeroporto.TransitionAltitude);
        Assert.Equal("LIRR", aeroporto.CenterId);
        Assert.False(aeroporto.IsMilitary);
        Assert.True(aeroporto.IsActive);
    }

    [Fact]
    public void SenzaIcaoDiQuattroLettereNonEntra()
    {
        // Riga vera: un eliporto americano il cui campo 'icao' vale "00A".
        var dto = Airports("""
            [{"military":false,"icao":"00A","iata":null,"name":"Total Rf Heliport","countryId":"US",
              "centerId":"SABA","latitude":40.07,"longitude":-74.93,"elevation":11,"magnetic":0,
              "transitionAltitude":0,"status":true}]
            """);

        Assert.Empty(IvaoAirportMapper.ToAirports(dto, Now));
    }

    [Fact]
    public void UnCodiceIataDiQuattroCaratteriSiScarta()
    {
        // La colonna e' CHAR(3), e uno IATA di quattro caratteri non esiste:
        // IVAO ne manda qualcuno lo stesso.
        var dto = Airports("""
            [{"military":false,"icao":"LIRQ","iata":"FLRX","name":"Firenze","countryId":"IT",
              "latitude":43.81,"longitude":11.20,"elevation":142,"magnetic":3,
              "transitionAltitude":6000,"status":true}]
            """);

        Assert.Null(Assert.Single(IvaoAirportMapper.ToAirports(dto, Now)).Iata);
    }

    [Fact]
    public void UnaQuotaDiTransizioneNegativaNonEUnaQuota()
    {
        var dto = Airports("""
            [{"military":false,"icao":"LIPZ","iata":"VCE","name":"Venezia","countryId":"IT",
              "latitude":45.50,"longitude":12.35,"elevation":7,"magnetic":3,
              "transitionAltitude":-1,"status":true}]
            """);

        Assert.Null(Assert.Single(IvaoAirportMapper.ToAirports(dto, Now)).TransitionAltitude);
    }

    [Fact]
    public void IlCampoVuotoValeQuantoIlNullo_perche_laFonteAlternaIDue()
    {
        // Verificato il 28/08/2026: due estrazioni di /v2/airports/all a un'ora
        // di distanza, una con null e una con "" sugli stessi campi. Un
        // deserializzatore rigido faceva fallire l'intero catalogo per un dato
        // che nemmeno ci serviva.
        var conNull = Airports("""
            [{"military":false,"icao":"LIQS","iata":null,"name":"Siena","countryId":"IT",
              "centerId":null,"latitude":43.25,"longitude":11.25,"elevation":null,"magnetic":3,
              "transitionAltitude":null,"transitionLevel":null,"status":true}]
            """);

        var conVuoto = Airports("""
            [{"military":false,"icao":"LIQS","iata":"","name":"Siena","countryId":"IT",
              "centerId":"","latitude":43.25,"longitude":11.25,"elevation":"","magnetic":3,
              "transitionAltitude":"","transitionLevel":"","status":true}]
            """);

        var a = Assert.Single(IvaoAirportMapper.ToAirports(conNull, Now));
        var b = Assert.Single(IvaoAirportMapper.ToAirports(conVuoto, Now));

        Assert.Null(a.ElevationFt);
        Assert.Null(b.ElevationFt);
        Assert.Null(a.TransitionAltitude);
        Assert.Null(b.TransitionAltitude);
        Assert.Null(a.CenterId);
        Assert.Null(b.CenterId);
        Assert.Equal(a.Lat, b.Lat);
        Assert.Equal(3.0m, b.MagneticVariation);
    }

    [Fact]
    public void UnaQuotaDiTransizioneImpossibileNonEUnaQuota()
    {
        // Nella fonte compare anche 130.000 piedi.
        var dto = Airports("""
            [{"military":false,"icao":"LIRN","iata":"NAP","name":"Napoli","countryId":"IT",
              "latitude":40.88,"longitude":14.29,"elevation":294,"magnetic":3,
              "transitionAltitude":130000,"status":true}]
            """);

        Assert.Null(Assert.Single(IvaoAirportMapper.ToAirports(dto, Now)).TransitionAltitude);
    }

    [Fact]
    public void IlPrefissoRwSparisce_perche_laPistaSiChiama16L()
    {
        var dto = Runways("""
            [{"id":11661,"airportIcao":"LIRF","runway":"RW16L","length":12802,"bearing":161,
              "latitude":41.8459694444,"longitude":12.2614944444,"elevation":14,"width":60}]
            """);

        var testata = Assert.Single(IvaoAirportMapper.ToRunways(dto, "LIRF", Now));

        Assert.Equal("16L", testata.Ident);
        Assert.Equal(161.0m, testata.BearingMagneticDeg);   // MAGNETICA, non vera
        Assert.Equal(12802, testata.LengthFt);
        Assert.Equal(60, testata.WidthFt);
        Assert.Equal(14, testata.ElevationFt);
        Assert.Equal(41.8459694444, testata.LatThreshold, 8);
    }

    [Fact]
    public void UnaTestataSenzaCoordinateNonServeANulla()
    {
        var dto = Runways("""
            [{"id":1,"airportIcao":"LIRF","runway":"RW16C","length":11818,"bearing":163,
              "latitude":null,"longitude":null,"elevation":11,"width":60}]
            """);

        Assert.Empty(IvaoAirportMapper.ToRunways(dto, "LIRF", Now));
    }
}
