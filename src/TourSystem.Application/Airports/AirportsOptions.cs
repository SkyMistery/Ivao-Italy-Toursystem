namespace TourSystem.Application.Airports;

/// <summary>
/// La cache aeroporti. La fonte è l'API IVAO (ADR-049): gli aeroporti in una
/// richiesta sola, le piste su richiesta per gli aeroporti che servono.
/// </summary>
public sealed class AirportsOptions
{
    public const string SectionName = "Airports";

    /// <summary>
    /// Dopo quanti giorni il catalogo si considera vecchio. Gli aeroporti non
    /// cambiano spesso, e chiedere 14 MB a ogni avvio sarebbe maleducazione
    /// verso un'API che ci ospita gratis.
    /// </summary>
    public int RefreshAfterDays { get; set; } = 30;

    /// <summary>
    /// Dopo quanti giorni si richiedono le piste di un aeroporto già in cache.
    /// Più lungo del catalogo: le piste si chiedono una alla volta, e nella
    /// fonte molte non cambiano dal 2020.
    /// </summary>
    public int RunwayRefreshAfterDays { get; set; } = 90;

    /// <summary>
    /// Se allineare all'avvio quando la cache è vuota o vecchia. Si spegne per
    /// i test e per gli ambienti senza rete.
    /// </summary>
    public bool SyncOnStartup { get; set; } = true;

    /// <summary>
    /// Se passare OurAirports come complemento dopo IVAO: riempie i buchi e
    /// aggiunge gli aeroporti che IVAO non conosce (ADR-049). Si spegne per
    /// avere una fonte sola, al prezzo dei buchi.
    /// </summary>
    public bool UseOurAirportsComplement { get; set; } = true;

    /// <summary>OurAirports, pubblico dominio. ~13 MB.</summary>
    public string OurAirportsAirportsUrl { get; set; } =
        "https://davidmegginson.github.io/ourairports-data/airports.csv";

    /// <summary>~4 MB.</summary>
    public string OurAirportsRunwaysUrl { get; set; } =
        "https://davidmegginson.github.io/ourairports-data/runways.csv";
}


