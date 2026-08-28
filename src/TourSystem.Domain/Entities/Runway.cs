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

    /// <summary>
    /// Prua <b>magnetica</b> in gradi: è il numero dipinto sulla pista.
    /// Confrontarla con una rotta vera senza applicare la variazione magnetica
    /// dell'aeroporto è il modo più facile di sbagliare il check 10.
    /// </summary>
    public decimal? BearingMagneticDeg { get; set; }

    public int? LengthFt { get; set; }
    public int? WidthFt { get; set; }
    public int? ElevationFt { get; set; }

    /// <summary>
    /// Quale fonte ha prodotto questa riga. Da OurAirports la prua arriva
    /// <b>vera</b> e viene convertita in magnetica con la variazione
    /// dell'aeroporto, così la colonna conserva un significato solo.
    /// </summary>
    public string Source { get; set; } = AirportSources.Ivao;

    public DateTime SyncedAt { get; set; }
}
