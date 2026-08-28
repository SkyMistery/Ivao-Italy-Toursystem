namespace TourSystem.Domain.Entities;

/// <summary>
/// Un aeroporto, copiato da OurAirports (pubblico dominio). È una <b>cache</b>:
/// la fonte è fuori, qui c'è una fotografia con la data in cui è stata presa.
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
    public int? ElevationFt { get; set; }

    /// <summary>UTC. Quando questa riga è stata allineata alla fonte.</summary>
    public DateTime SyncedAt { get; set; }
}
