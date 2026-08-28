using System.Text.Json.Serialization;
using TourSystem.Domain.Entities;
using TourSystem.Infrastructure.Ivao;

namespace TourSystem.Infrastructure.Airports;

/// <summary>
/// Un aeroporto come lo manda <c>/v2/airports/all</c>. Ogni numero opzionale
/// passa dai convertitori tolleranti: la fonte alterna <c>null</c> e <c>""</c>
/// fra una chiamata e l'altra (vedi <see cref="LenientInt32Converter"/>).
/// </summary>
public sealed class IvaoAirportDto
{
    public string? Icao { get; init; }
    public string? Iata { get; init; }
    public string? Name { get; init; }
    public string? CountryId { get; init; }
    public string? CenterId { get; init; }

    [JsonConverter(typeof(LenientDoubleConverter))]
    public double? Latitude { get; init; }

    [JsonConverter(typeof(LenientDoubleConverter))]
    public double? Longitude { get; init; }

    [JsonConverter(typeof(LenientInt32Converter))]
    public int? Elevation { get; init; }

    [JsonConverter(typeof(LenientDoubleConverter))]
    public double? Magnetic { get; init; }

    [JsonConverter(typeof(LenientInt32Converter))]
    public int? TransitionAltitude { get; init; }

    public bool Military { get; init; }
    public bool Status { get; init; }
}

/// <summary>Una testata come la manda <c>/v2/airports/{icao}/runways</c>.</summary>
public sealed class IvaoRunwayDto
{
    public string? AirportIcao { get; init; }
    public string? Runway { get; init; }

    [JsonConverter(typeof(LenientInt32Converter))]
    public int? Length { get; init; }

    [JsonConverter(typeof(LenientInt32Converter))]
    public int? Width { get; init; }

    [JsonConverter(typeof(LenientDoubleConverter))]
    public double? Bearing { get; init; }

    [JsonConverter(typeof(LenientDoubleConverter))]
    public double? Latitude { get; init; }

    [JsonConverter(typeof(LenientDoubleConverter))]
    public double? Longitude { get; init; }

    [JsonConverter(typeof(LenientInt32Converter))]
    public int? Elevation { get; init; }
}

/// <summary>
/// Traduce le risposte dell'API IVAO nelle due tabelle di cache. Le decisioni
/// di filtraggio stanno tutte qui, che è anche l'unica parte di questo
/// passaggio che si può provare senza rete.
/// </summary>
public static class IvaoAirportMapper
{
    public static IEnumerable<Airport> ToAirports(
        IEnumerable<IvaoAirportDto> source, DateTime syncedAt)
    {
        ArgumentNullException.ThrowIfNull(source);

        foreach (var dto in source)
        {
            var icao = NormaliseIcao(dto.Icao);
            if (icao is null || dto.Latitude is not { } lat || dto.Longitude is not { } lon)
            {
                continue;
            }

            yield return new Airport
            {
                Icao = icao,
                // IVAO manda anche codici di quattro caratteri in questo campo:
                // la colonna è CHAR(3) e uno IATA di quattro non esiste.
                Iata = dto.Iata?.Length == 3 && dto.Iata.All(char.IsAsciiLetter)
                    ? dto.Iata.ToUpperInvariant()
                    : null,
                Name = Truncate(dto.Name, 160),
                Country = dto.CountryId?.Length == 2 ? dto.CountryId.ToUpperInvariant() : null,
                Lat = lat,
                Lon = lon,
                ElevationFt = dto.Elevation,
                MagneticVariation = dto.Magnetic is { } m and >= -180 and <= 180
                    ? Math.Round((decimal)m, 1)
                    : null,
                // Nella fonte compaiono -1 e 130.000, che quote di transizione
                // non sono: sopra i 30.000 piedi non ne esistono al mondo.
                TransitionAltitude = dto.TransitionAltitude is > 0 and <= 30_000
                    ? dto.TransitionAltitude
                    : null,
                CenterId = NormaliseIcao(dto.CenterId),
                IsMilitary = dto.Military,
                IsActive = dto.Status,
                SyncedAt = syncedAt,
            };
        }
    }

    public static IEnumerable<Runway> ToRunways(
        IEnumerable<IvaoRunwayDto> source, string icao, DateTime syncedAt)
    {
        ArgumentNullException.ThrowIfNull(source);

        foreach (var dto in source)
        {
            var ident = NormaliseRunway(dto.Runway);
            if (ident is null || dto.Latitude is not { } lat || dto.Longitude is not { } lon)
            {
                continue;
            }

            yield return new Runway
            {
                Icao = icao,
                Ident = ident,
                LatThreshold = lat,
                LonThreshold = lon,
                BearingMagneticDeg = dto.Bearing is { } b and >= 0 and <= 360
                    ? Math.Round((decimal)b, 1)
                    : null,
                LengthFt = dto.Length,
                WidthFt = dto.Width,
                ElevationFt = dto.Elevation,
                SyncedAt = syncedAt,
            };
        }
    }

    /// <summary>
    /// IVAO scrive le piste come <c>RW16L</c>. Il prefisso si toglie: sulle
    /// carte, nei NOTAM e nella bocca dei piloti quella pista è la <c>16L</c>,
    /// ed è così che verrà scritta nelle regole di leg.
    /// </summary>
    private static string? NormaliseRunway(string? runway)
    {
        if (string.IsNullOrWhiteSpace(runway))
        {
            return null;
        }

        var ident = runway.Trim().ToUpperInvariant();
        if (ident.StartsWith("RW", StringComparison.Ordinal) && ident.Length > 2)
        {
            ident = ident[2..];
        }

        return ident.Length is > 0 and <= 6 ? ident : null;
    }

    private static string? NormaliseIcao(string? candidate)
    {
        if (candidate is null || candidate.Length != 4)
        {
            return null;
        }

        var icao = candidate.ToUpperInvariant();
        return icao.All(char.IsAsciiLetterUpper) ? icao : null;
    }

    private static string? Truncate(string? value, int max) =>
        string.IsNullOrWhiteSpace(value) ? null
        : value.Length <= max ? value
        : value[..max];
}
