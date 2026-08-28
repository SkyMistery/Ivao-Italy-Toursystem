using System.Globalization;
using TourSystem.Domain.Entities;

namespace TourSystem.Infrastructure.Airports;

/// <summary>
/// Traduce i CSV di OurAirports nelle due tabelle di cache. Le scelte di
/// filtraggio stanno qui, in un posto solo, perché sono le uniche decisioni
/// vere di questo passaggio.
/// </summary>
public static class OurAirportsParser
{
    /// <summary>
    /// Gli aeroporti utilizzabili. Si scarta ciò che <b>non ha un ICAO</b> —
    /// migliaia di campi di volo americani hanno solo un codice locale, e senza
    /// ICAO non possono comparire in una leg — e ciò che è <c>closed</c>: un
    /// aeroporto chiuso in un tour è un errore di authoring, e il posto giusto
    /// per fermarlo è non averlo in catalogo.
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
                SyncedAt = syncedAt,
            };
        }
    }

    /// <summary>
    /// Le testate di pista. Ogni riga del CSV descrive <b>una pista con due
    /// testate</b> (<c>le_</c> e <c>he_</c>): ne escono due righe, che è la
    /// forma che serve al check <c>landing_runway</c>. Le piste chiuse si
    /// scartano, e una testata senza coordinate della soglia non serve a nulla.
    /// </summary>
    public static IEnumerable<Runway> ParseRunways(TextReader csv, DateTime syncedAt)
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

                yield return new Runway
                {
                    Icao = icao,
                    Ident = ident,
                    LatThreshold = lat,
                    LonThreshold = lon,
                    HeadingDeg = TryDouble(Value(row, $"{end}_heading_degT"), out var heading)
                        ? Math.Round((decimal)heading, 1)
                        : null,
                    LengthFt = length,
                    SyncedAt = syncedAt,
                };
            }
        }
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
