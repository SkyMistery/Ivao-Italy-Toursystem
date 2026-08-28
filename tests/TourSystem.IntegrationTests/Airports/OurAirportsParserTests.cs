using TourSystem.Infrastructure.Airports;

namespace TourSystem.IntegrationTests.Airports;

/// <summary>
/// Il parsing dei CSV di OurAirports. Le intestazioni e le righe di esempio sono
/// copiate dai file veri del 28/08/2026, non inventate.
/// </summary>
public sealed class OurAirportsParserTests
{
    private const string AirportHeader =
        "\"id\",\"ident\",\"type\",\"name\",\"latitude_deg\",\"longitude_deg\",\"elevation_ft\","
        + "\"continent\",\"iso_country\",\"iso_region\",\"municipality\",\"scheduled_service\","
        + "\"icao_code\",\"iata_code\",\"gps_code\",\"local_code\",\"home_link\",\"wikipedia_link\",\"keywords\"";

    private const string RunwayHeader =
        "\"id\",\"airport_ref\",\"airport_ident\",\"length_ft\",\"width_ft\",\"surface\",\"lighted\","
        + "\"closed\",\"le_ident\",\"le_latitude_deg\",\"le_longitude_deg\",\"le_elevation_ft\","
        + "\"le_heading_degT\",\"le_displaced_threshold_ft\",\"he_ident\",\"he_latitude_deg\","
        + "\"he_longitude_deg\",\"he_elevation_ft\",\"he_heading_degT\",\"he_displaced_threshold_ft\"";

    private static readonly DateTime Now = new(2026, 8, 28, 12, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void UnAeroportoConIcaoEntraInCatalogo()
    {
        var csv = AirportHeader + "\n"
            + "3532,\"LIRF\",\"large_airport\",\"Leonardo da Vinci-Fiumicino Airport\",41.8045,12.2508,"
            + "13,\"EU\",\"IT\",\"IT-62\",\"Rome\",\"yes\",\"LIRF\",\"FCO\",\"LIRF\",,,,\n";

        var aeroporto = Assert.Single(OurAirportsParser.ParseAirports(new StringReader(csv), Now));

        Assert.Equal("LIRF", aeroporto.Icao);
        Assert.Equal("FCO", aeroporto.Iata);
        Assert.Equal("IT", aeroporto.Country);
        Assert.Equal(41.8045, aeroporto.Lat, 4);
        Assert.Equal(12.2508, aeroporto.Lon, 4);
        Assert.Equal(13, aeroporto.ElevationFt);
        Assert.Equal(Now, aeroporto.SyncedAt);
    }

    [Fact]
    public void SenzaIcaoNonEntra_ancheSeHaUnCodiceLocaleDiQuattroCaratteri()
    {
        // Riga vera: un eliporto americano con ident "00A" e gps_code "K00A".
        // Quel K00A non è un ICAO, ed entrarci dentro riempirebbe il catalogo di
        // decine di migliaia di codici che nessun piano di volo accetterebbe.
        var csv = AirportHeader + "\n"
            + "6523,\"00A\",\"heliport\",\"Total RF Heliport\",40.070985,-74.933689,11,\"NA\",\"US\","
            + "\"US-PA\",\"Bensalem\",\"no\",,,\"K00A\",\"00A\",,,\n";

        Assert.Empty(OurAirportsParser.ParseAirports(new StringReader(csv), Now));
    }

    [Fact]
    public void UnAeroportoChiusoNonEntra()
    {
        var csv = AirportHeader + "\n"
            + "1,\"LIXX\",\"closed\",\"Chiuso\",45.0,9.0,100,\"EU\",\"IT\",\"IT-25\",\"X\",\"no\",\"LIXX\",,,,,,\n";

        Assert.Empty(OurAirportsParser.ParseAirports(new StringReader(csv), Now));
    }

    [Fact]
    public void LeVirgoleEleVirgoletteDentroINomiNonRomponoNulla()
    {
        var csv = AirportHeader + "\n"
            + "2,\"LIME\",\"medium_airport\",\"Milan \"\"Orio al Serio\"\", Bergamo\",45.6739,9.7042,"
            + "782,\"EU\",\"IT\",\"IT-25\",\"Bergamo\",\"yes\",\"LIME\",\"BGY\",,,,,\n";

        var aeroporto = Assert.Single(OurAirportsParser.ParseAirports(new StringReader(csv), Now));

        Assert.Equal("Milan \"Orio al Serio\", Bergamo", aeroporto.Name);
        Assert.Equal("BGY", aeroporto.Iata);
    }

    [Fact]
    public void UnaPistaDiventaDueTestate()
    {
        var csv = RunwayHeader + "\n"
            + "1,3532,\"LIRF\",12841,197,\"ASP\",1,0,\"16L\",41.8206,12.2394,13,161.0,0,"
            + "\"34R\",41.7856,12.2578,10,341.0,0\n";

        var testate = OurAirportsParser.ParseRunways(new StringReader(csv), Now).ToList();

        Assert.Equal(2, testate.Count);
        Assert.Equal(["16L", "34R"], testate.Select(t => t.Ident));
        Assert.All(testate, t => Assert.Equal("LIRF", t.Icao));
        Assert.All(testate, t => Assert.Equal(12841, t.LengthFt));
        Assert.Equal(161.0m, testate[0].HeadingDeg);
        Assert.Equal(41.8206, testate[0].LatThreshold, 4);
    }

    [Fact]
    public void UnaTestataSenzaCoordinateNonServeANulla()
    {
        // Riga vera: l'eliporto 00A ha una "pista" H1 senza coordinate.
        var csv = RunwayHeader + "\n"
            + "269408,6523,\"00A\",80,80,\"ASPH-G\",1,0,\"H1\",,,,,,,,,,,\n"
            + "2,3532,\"LIRF\",12841,197,\"ASP\",1,0,\"16L\",41.8206,12.2394,13,,0,\"34R\",,,,,\n";

        var testata = Assert.Single(OurAirportsParser.ParseRunways(new StringReader(csv), Now));

        Assert.Equal("16L", testata.Ident);
        Assert.Null(testata.HeadingDeg);   // nella fonte manca spesso
    }

    [Fact]
    public void UnaPistaChiusaNonEntra()
    {
        var csv = RunwayHeader + "\n"
            + "3,3532,\"LIRF\",8000,150,\"ASP\",1,1,\"07\",41.80,12.23,13,70.0,0,\"25\",41.81,12.25,13,250.0,0\n";

        Assert.Empty(OurAirportsParser.ParseRunways(new StringReader(csv), Now));
    }

    [Fact]
    public void UnFileVuotoOSoloIntestazioneNonProduceNulla()
    {
        Assert.Empty(OurAirportsParser.ParseAirports(new StringReader(""), Now));
        Assert.Empty(OurAirportsParser.ParseAirports(new StringReader(AirportHeader + "\n"), Now));
    }
}
