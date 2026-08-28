namespace TourSystem.Application.Authoring;

/// <summary>
/// Che cosa il file pretende di essere. La distinzione non è pedanteria: senza,
/// importare un file che contiene <b>un</b> tour cancellerebbe il resto della
/// stagione — ed è un errore che si fa davvero, con un foglio filtrato o un file
/// sbagliato.
/// </summary>
public enum ImportMode
{
    /// <summary>
    /// Il file aggiunge e aggiorna; quello che non contiene non viene toccato.
    /// È il default, ed è la modalità in cui non si può distruggere niente.
    /// </summary>
    Merge,

    /// <summary>
    /// Il file è la stagione intera: le leg che non contiene vengono ritirate o
    /// cancellate. Si sceglie apposta, guardando prima l'anteprima.
    /// </summary>
    Replace,
}

/// <summary>Quanto è stato fatto.</summary>
public sealed record ImportCounters(
    int ToursCreated,
    int ToursUpdated,
    int LegsCreated,
    int LegsUpdated,
    int LegsRetired,
    int LegsDeleted);

/// <summary>
/// L'esito di un'importazione. Se <see cref="Applied"/> è falso non è stato
/// scritto <b>niente</b>: il rifiuto è in blocco, mai a metà (ADR-028).
/// </summary>
public sealed record ImportOutcome(
    bool Applied,
    SeasonDiff Diff,
    IReadOnlyList<PlanIssue> Refusals,
    ImportCounters Counters);
