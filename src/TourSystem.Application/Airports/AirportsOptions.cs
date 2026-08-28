namespace TourSystem.Application.Airports;

/// <summary>
/// La cache aeroporti. Gli indirizzi sono configurazione e non costanti: la
/// fonte è di pubblico dominio ma non è nostra, e il giorno che si sposta non
/// si ricompila nulla.
/// </summary>
public sealed class AirportsOptions
{
    public const string SectionName = "Airports";

    /// <summary>OurAirports, pubblico dominio. ~12 MB.</summary>
    public string AirportsUrl { get; set; } =
        "https://davidmegginson.github.io/ourairports-data/airports.csv";

    /// <summary>~4 MB.</summary>
    public string RunwaysUrl { get; set; } =
        "https://davidmegginson.github.io/ourairports-data/runways.csv";

    /// <summary>
    /// Dopo quanti giorni la cache si considera vecchia. Gli aeroporti non
    /// cambiano spesso, e scaricare 16 MB a ogni avvio sarebbe maleducazione
    /// verso chi ci ospita i dati gratis.
    /// </summary>
    public int RefreshAfterDays { get; set; } = 30;

    /// <summary>
    /// Se allineare all'avvio quando la cache è vuota o vecchia. Si spegne per
    /// i test e per gli ambienti senza rete.
    /// </summary>
    public bool SyncOnStartup { get; set; } = true;
}

/// <summary>Quanto è entrato in cache.</summary>
public sealed record AirportSyncResult(int Airports, int Runways, int RunwaysSkipped);
