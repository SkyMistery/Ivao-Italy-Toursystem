namespace TourSystem.Domain.Entities;

/// <summary>
/// Un aeroporto, copiato dall'API IVAO (ADR-049). È una <b>cache</b>: la fonte è
/// fuori, qui c'è una fotografia con la data in cui è stata presa.
/// </summary>
public sealed class Airport
{
    /// <summary>Il codice ICAO, quattro lettere maiuscole. È la chiave.</summary>
    public required string Icao { get; init; }

    public string? Iata { get; set; }
    public string? Name { get; set; }

    /// <summary>Codice ISO a due lettere del paese.</summary>
    public string? Country { get; set; }

    public double Lat { get; set; }
    public double Lon { get; set; }
    /// <summary>Manca per circa un aeroporto su cinque.</summary>
    public int? ElevationFt { get; set; }

    /// <summary>
    /// Variazione magnetica in gradi, positiva a est. È ciò che permette di
    /// confrontare una prua magnetica — quella dipinta sulla pista — con una
    /// rotta vera, senza interrogare il modello magnetico.
    /// </summary>
    public decimal? MagneticVariation { get; set; }

    public int? TransitionAltitude { get; set; }

    /// <summary>Il FIR di competenza. IVAO lo conosce per meno della metà.</summary>
    public string? CenterId { get; set; }

    public bool IsMilitary { get; set; }

    /// <summary>Se IVAO lo considera operativo.</summary>
    public bool IsActive { get; set; } = true;

    /// <summary>
    /// Quale fonte ha prodotto questa riga: <see cref="AirportSources"/>. Un
    /// aeroporto marcato <c>ourairports</c> è un aeroporto che <b>IVAO non
    /// conosce</b> — non è un errore, ma l'authoring deve dirlo a chi lo mette
    /// in un tour.
    /// </summary>
    public string Source { get; set; } = AirportSources.Ivao;

    /// <summary>UTC. Quando questa riga è stata allineata alla fonte.</summary>
    public DateTime SyncedAt { get; set; }
}
