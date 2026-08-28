namespace TourSystem.Domain.Entities;

/// <summary>
/// Una <b>testata</b> di pista: la 16 e la 34 sono due righe, non una. Serve al
/// check <c>landing_runway</c> del livello A, che confronta posizione e prua al
/// contatto con la soglia.
/// </summary>
public sealed class Runway
{
    public required string Icao { get; init; }

    /// <summary>Identificativo della testata, es. <c>16L</c>.</summary>
    public required string Ident { get; init; }

    public double LatThreshold { get; set; }
    public double LonThreshold { get; set; }

    /// <summary>Prua vera in gradi. Nella fonte manca spesso: resta nullable.</summary>
    public decimal? HeadingDeg { get; set; }

    public int? LengthFt { get; set; }

    public DateTime SyncedAt { get; set; }
}
