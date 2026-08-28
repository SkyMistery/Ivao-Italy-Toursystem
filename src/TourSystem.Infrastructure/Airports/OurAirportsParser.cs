using System.Globalization;
using TourSystem.Domain.Entities;

namespace TourSystem.Infrastructure.Airports;

/// <summary>
/// Una testata come la descrive OurAirports. La prua è <b>vera</b>: la
/// conversione in magnetica ha bisogno della variazione dell'aeroporto, che
/// arriva da IVAO, e avviene quindi più avanti — non qui.
/// </summary>
public sealed record OurAirportsRunway(
    string Icao,
    string Ident,
    double LatThreshold,
    double LonThreshold,
    double? TrueHeadingDeg,
    int? LengthFt);

/// <summary>
/// Legge i CSV di OurAirports (pubblico dominio), che servono da
/// <b>complemento</b> a IVAO: riempiono i campi che IVAO non ha e aggiungono
/// gli aeroporti che IVAO non conosce (ADR-049).
/// </summary>
public static class OurAirportsParser
{
    /// <summary>
    /// Gli aeroporti utilizzabili. Si scarta ciò che non ha un ICAO — migliaia
    /// di campi di volo hanno solo un codice locale — e ciò che è
    /// <c>closed</c>.
    /// </summary>
    public static IEnumerable<Airport> ParseAirports(TextReader csv, DateTime syncedAt)
    {
        foreach (var row in DelimitedReader.ReadRows(csv))
        {
            if (string.Equals(Value(row, "type"), "closed", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var icao = NormaliseIcao(Value(row, "icao_code")) ?? NormaliseIcao(Value(row, "ident"));
            if (icao is null)
            {
                continue;
            }

            if (!TryDouble(Value(row, "latitude_deg"), out var lat)
                || !TryDouble(Value(row, "longitude_deg"), out var lon))
            {
                continue;
            }

            yield return new Airport
            {
                Icao = icao,
                Iata = NormaliseIata(Value(row, "iata_code")),
                Name = Truncate(Value(row, "name"), 160),
                Country = NormaliseCountry(Value(row, "iso_country")),
                Lat = lat,
                Lon = lon,
                ElevationFt = TryInt(Value(row, "elevation_ft"), out var elevation) ? elevation : null,
                Source = AirportSources.OurAirports,
                SyncedAt = syncedAt,
            };
        }
    }

    /// <summary>
    /// Le testate di pista. Ogni riga del CSV descrive una pista con
    /// <b>due</b> testate (<c>le_</c> e <c>he_</c>): ne escono due righe.
    /// </summary>
    public static IEnumerable<OurAirportsRunway> ParseRunways(TextReader csv)
    {
        foreach (var row in DelimitedReader.ReadRows(csv))
        {
            if (Value(row, "closed") is "1" or "yes")
            {
                continue;
            }

            var icao = NormaliseIcao(Value(row, "airport_ident"));
            if (icao is null)
            {
                continue;
            }

            var length = TryInt(Value(row, "length_ft"), out var ft) ? ft : (int?)null;

            foreach (var end in (string[])["le", "he"])
            {
                var ident = Truncate(Value(row, $"{end}_ident"), 6)?.ToUpperInvariant();
                if (string.IsNullOrEmpty(ident))
                {
                    continue;
                }

                if (!TryDouble(Value(row, $"{end}_latitude_deg"), out var lat)
                    || !TryDouble(Value(row, $"{end}_longitude_deg"), out var lon))
                {
                    continue;
                }

                yield return new OurAirportsRunway(
                    icao,
                    ident,
                    lat,
                    lon,
                    TryDouble(Value(row, $"{end}_heading_degT"), out var heading) ? heading : null,
                    length);
            }
        }
    }

    /// <summary>
    /// Da prua vera a prua magnetica: <c>magnetica = vera − variazione</c>, con
    /// la variazione positiva a est. È la conversione che permette di tenere una
    /// colonna sola con un significato solo — e senza la variazione, che arriva
    /// da IVAO, la prua di OurAirports non è confrontabile con quella dipinta
    /// sulla pista.
    /// </summary>
    public static decimal? ToMagnetic(double? trueHeading, decimal? variation)
    {
        if (trueHeading is not { } heading || variation is not { } declination)
        {
            return null;
        }

        var magnetic = (decimal)heading - declination;

        while (magnetic < 0)
        {
            magnetic += 360;
        }

        while (magnetic >= 360)
        {
            magnetic -= 360;
        }

        return Math.Round(magnetic, 1);
    }

    private static string Value(IReadOnlyDictionary<string, string> row, string column) =>
        row.TryGetValue(column, out var value) ? value.Trim() : string.Empty;

    private static string? NormaliseIcao(string? candidate)
    {
        if (candidate is null || candidate.Length != 4)
        {
            return null;
        }

        var icao = candidate.ToUpperInvariant();
        return icao.All(char.IsAsciiLetterUpper) ? icao : null;
    }

    private static string? NormaliseIata(string? candidate) =>
        candidate?.Length == 3 && candidate.All(char.IsAsciiLetter)
            ? candidate.ToUpperInvariant()
            : null;

    private static string? NormaliseCountry(string? candidate) =>
        candidate?.Length == 2 && candidate.All(char.IsAsciiLetter)
            ? candidate.ToUpperInvariant()
            : null;

    private static string? Truncate(string? value, int max) =>
        string.IsNullOrEmpty(value) ? null
        : value.Length <= max ? value
        : value[..max];

    private static bool TryDouble(string value, out double result) =>
        double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out result);

    private static bool TryInt(string value, out int result) =>
        int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out result);
}
