namespace TourSystem.Domain.Entities.Pireps;

/// <summary>
/// Un motivo del catalogo: il perché di una decisione, in forma di codice e non
/// di prosa. È ciò che rende contabile «terza volta che sbaglia i livelli
/// semicircolari» — che oggi si ricostruisce leggendo ottanta righe di testo
/// libero (§5.2).
/// </summary>
public sealed class ReasonCode
{
    public int Id { get; init; }

    /// <summary>Univoco in tutto il sistema: <c>pilot_record_reason</c> punta a questo.</summary>
    public required string Code { get; init; }

    /// <summary><c>null</c> = codice comune, non di una divisione sola.</summary>
    public int? DivisionId { get; set; }

    public string? Category { get; set; }
    public string? LabelIt { get; set; }
    public string? LabelEn { get; set; }

    /// <summary><c>info</c> · <c>warning</c> · <c>fail</c>. Suggerisce, non decide (§7.6.1).</summary>
    public string? DefaultSeverity { get; set; }

    /// <summary>
    /// <c>false</c> = nato al volo da una decisione, e da rivedere: serve a non
    /// costringere il validatore a fermarsi quando il motivo giusto non c'è
    /// ancora in catalogo.
    /// ⚠️ Quella strada <b>non esiste ancora</b>: nessuno scrive mai <c>false</c>
    /// qui, e un motivo fuori catalogo viene rifiutato.
    /// </summary>
    public bool IsMapped { get; set; } = true;

    public bool IsActive { get; set; } = true;
}

/// <summary>
/// Una riga del dossier del pilota: il sostituto del campo <c>User-Info</c>
/// dell'as-is, che era un testo libero in cui tutto stava insieme e niente si
/// poteva contare.
/// <para>
/// ⚠️ Chi scriverà la lettura di queste righe ha due obblighi che <b>qui non
/// sono ancora implementati da nessuno</b>, perché nessuno le legge ancora: il
/// dossier non si mostra al pilota (§3.2), e ogni accesso si traccia in
/// <c>dossier_access_log</c> (§11.2).
/// </para>
/// </summary>
public sealed class PilotRecord
{
    public long Id { get; init; }
    public required int DivisionId { get; init; }
    public required int PilotVid { get; init; }

    /// <summary>Il giorno dell'evento, non quello della decisione.</summary>
    public required DateOnly OccurredOn { get; init; }

    public int? TourId { get; init; }
    public int? LegId { get; init; }
    public int? PirepId { get; init; }

    /// <summary><see cref="RecordSeverities"/>.</summary>
    public required string Severity { get; init; }

    /// <summary>
    /// Che cosa suggeriva la soglia. Il validatore può discostarsene per
    /// qualunque ragione ritenga valida, ma allora la ragione la scrive: è ciò
    /// che rende leggibile a posteriori perché un caso è stato trattato
    /// diversamente dagli altri (§7.6.1).
    /// </summary>
    public string? SuggestedSeverity { get; init; }

    public string? DeviationReason { get; init; }
    public string? Note { get; init; }

    /// <summary>Quando il warning smette di contare (§7.6.1). <c>null</c> = non decade.</summary>
    public DateOnly? ExpiresOn { get; init; }

    /// <summary>
    /// Quando la potatura ha svuotato note e motivazioni (ADR-041): il conteggio
    /// è permanente, il testo no. Serve a non confondere «nessuna nota» con
    /// «nota cancellata».
    /// </summary>
    public DateTime? PrunedAt { get; set; }

    /// <summary>Arrivato dalla migrazione dallo storico HQ, non da una decisione nostra.</summary>
    public bool IsImported { get; init; }

    public int? CreatedByVid { get; init; }
    public DateTime CreatedAt { get; init; }
}

/// <summary>I valori che <c>ck_pr_sev</c> ammette.</summary>
public static class RecordSeverities
{
    /// <summary>Annotato, non disciplinare: non conta verso nessuna soglia.</summary>
    public const string Info = "info";

    public const string Warning = "warning";

    /// <summary>L'ultimo avviso: la prossima infrazione è un rigetto.</summary>
    public const string FinalWarning = "final_warning";

    public const string Rejection = "rejection";
}

/// <summary>Il legame fra una riga di dossier e i motivi che l'hanno prodotta.</summary>
public sealed class PilotRecordReason
{
    public required long RecordId { get; init; }
    public required string ReasonCode { get; init; }
}
