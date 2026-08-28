namespace TourSystem.Application.Authorization;

/// <summary>
/// Una riga della tabella di mappatura carica → ruolo (§4.1). Vive nella
/// configurazione di divisione, non nel codice: chi forka il progetto cambia i
/// codici delle proprie cariche senza toccare un sorgente (§9.5).
/// </summary>
public sealed class RoleMappingRule
{
    /// <summary>Codici esatti, es. <c>IT-DIR</c>.</summary>
    public IList<string> Match { get; init; } = [];

    /// <summary>Espressione regolare, es. <c>^IT-FOA\d+$</c>.</summary>
    public string? MatchPattern { get; init; }

    /// <summary>
    /// Espressione che descrive chi <b>può ricevere</b> il ruolo a mano, senza
    /// riceverlo: è così che «il validatore si sceglie, ma solo fra lo staff».
    /// </summary>
    public string? EligibleForManualGrant { get; init; }

    /// <summary>Il ruolo assegnato — o, per l'ultimo caso, assegnabile.</summary>
    public string Role { get; init; } = string.Empty;
}
