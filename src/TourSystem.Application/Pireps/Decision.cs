namespace TourSystem.Application.Pireps;

/// <summary>
/// I due esiti che il sistema sa portare a termine oggi.
/// <para>
/// ⚠️ Il terzo — <c>to_modify</c> — <b>non è qui apposta</b>: lo schema lo
/// ammette, ma nessuno ha ancora deciso come se ne esce (rilievo B1 di
/// <c>REVISIONE.md</c>). Sui dati veri del pannello HQ vale 2 casi su 6.975.
/// Aggiungerlo qui prima di quella decisione significherebbe produrre PIREP
/// che restano appesi per sempre, che è precisamente il difetto denunciato.
/// </para>
/// </summary>
public enum DecisionKind
{
    Accept,
    Reject,
}

/// <summary>
/// Che cosa il validatore ha deciso, e perché.
/// </summary>
/// <param name="ReasonCodes">
/// Almeno uno se non è un <see cref="DecisionKind.Accept"/> (§7.2): un rigetto
/// senza motivo non è difendibile davanti a chi lo riceve.
/// </param>
/// <param name="Severity">
/// <see cref="TourSystem.Domain.Entities.Pireps.RecordSeverities"/>, oppure
/// <c>null</c> per non scrivere niente nel dossier. Un'accettazione pulita non
/// lascia traccia disciplinare; un'accettazione «però attento ai livelli» sì, ed
/// è il caso che §7.6.1 vuole permettere.
/// </param>
/// <param name="SuggestedSeverity">Quella che suggeriva la soglia dei warning.</param>
/// <param name="DeviationReason">
/// Obbligatoria quando <paramref name="Severity"/> si scosta da
/// <paramref name="SuggestedSeverity"/>: la soglia suggerisce e non decide, ma
/// discostarsene resta una cosa che si spiega (§7.6.1).
/// </param>
/// <param name="Comment">Il commento della decisione, che il pilota leggerà.</param>
/// <param name="Note">La nota interna del dossier, che il pilota non vede (§3.2).</param>
public sealed record Decision(
    DecisionKind Kind,
    IReadOnlyList<string> ReasonCodes,
    string? Severity = null,
    string? SuggestedSeverity = null,
    string? DeviationReason = null,
    string? Comment = null,
    string? Note = null);

public enum DecisionStatus
{
    Recorded,

    /// <summary>
    /// Il lease non è più quello: nel frattempo è scaduto e qualcun altro ha
    /// deciso. La seconda decisione fallisce pulita invece di sovrascrivere
    /// in silenzio (§7.6, punto 4).
    /// </summary>
    Conflict,

    /// <summary>La decisione non sta in piedi, e il perché è nei problemi.</summary>
    Invalid,
}

public sealed record DecisionResult(
    DecisionStatus Status,
    IReadOnlyList<string> Problems,
    long? RecordId = null);
