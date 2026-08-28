namespace TourSystem.Application.Authoring;

/// <summary>Una posizione sulla superficie terrestre, in gradi decimali.</summary>
public readonly record struct GeoPoint(double Latitude, double Longitude);

/// <summary>
/// La distanza ortodromica fra due punti, in miglia nautiche.
/// <para>
/// È il numero che il completamento a distanza usa (ADR-043): si contano le GCD
/// fra i due aeroporti della leg, <b>non</b> le miglia effettivamente volate.
/// La differenza è voluta — chi allunga la rotta non guadagna traguardo, e chi
/// la accorcia non lo perde.
/// </para>
/// </summary>
public static class GreatCircle
{
    /// <summary>
    /// Raggio medio terrestre in miglia nautiche (6.371 km / 1,852). La Terra
    /// non è una sfera, ma su una distanza aeronautica lo scarto dalla formula
    /// ellissoidica è dell'ordine di qualche decimo di miglio su mille: sotto la
    /// precisione con cui questo numero viene poi usato.
    /// </summary>
    private const double EarthRadiusNm = 3440.0647948164;

    /// <summary>Formula dell'emisenoverso: stabile anche sulle distanze corte.</summary>
    public static double DistanceNm(GeoPoint from, GeoPoint to)
    {
        var lat1 = double.DegreesToRadians(from.Latitude);
        var lat2 = double.DegreesToRadians(to.Latitude);
        var deltaLat = lat2 - lat1;
        var deltaLon = double.DegreesToRadians(to.Longitude - from.Longitude);

        var sinLat = Math.Sin(deltaLat / 2);
        var sinLon = Math.Sin(deltaLon / 2);

        var h = (sinLat * sinLat) + (Math.Cos(lat1) * Math.Cos(lat2) * sinLon * sinLon);

        // Asin invece della formula con Atan2 sul coseno: sulle distanze brevi
        // — due aeroporti a dieci miglia — quella perde cifre significative.
        return 2 * EarthRadiusNm * Math.Asin(Math.Sqrt(Math.Min(1, h)));
    }

    /// <summary>
    /// Arrotondata a un decimale, come la vuole <c>leg.distance_nm</c>
    /// (<c>DECIMAL(7,1)</c>). Oltre il decimo di miglio si scriverebbero cifre
    /// che il database non conserva.
    /// </summary>
    public static decimal DistanceNmRounded(GeoPoint from, GeoPoint to) =>
        Math.Round((decimal)DistanceNm(from, to), 1);
}
