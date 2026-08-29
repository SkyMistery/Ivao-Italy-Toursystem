namespace TourSystem.Domain.Entities.Pireps;

/// <summary>
/// Il rapporto di volo: la dichiarazione del pilota di aver volato una leg, e
/// tutto ciò che la decisione umana su di essa produce.
/// <para>
/// È l'entità centrale di F2. Due cose che qui sembrano campi qualunque sono
/// invece vincoli del server, e vanno cercate in <c>db/schema.sql</c> prima di
/// toccarle: <c>open_key</c> — colonna generata STORED, non mappata perché la
/// calcola MariaDB — impedisce due PIREP aperti sulla stessa
/// <c>(pilota, leg)</c>; <c>ck_pirep_self_assign</c> e
/// <c>ck_pirep_self_decide</c> impediscono a un validatore di prendere in carico
/// o decidere un PIREP proprio (ADR-033).
/// </para>
/// </summary>
public sealed class Pirep
{
    public int Id { get; init; }
    public required int DivisionId { get; init; }

    public int? TourId { get; set; }
    public int? LegId { get; set; }
    public int? EventId { get; set; }
    public int? RotationAttemptId { get; set; }

    public required int PilotVid { get; init; }

    /// <summary><see cref="PirepStatuses"/>.</summary>
    public string Status { get; set; } = PirepStatuses.Submitted;

    public DateTime SubmittedAt { get; set; }

    /// <summary>
    /// Il giorno del volo per il tetto giornaliero (CHK_18). Lo calcola
    /// l'applicazione e non una colonna generata, perché <c>CONVERT_TZ</c> non è
    /// deterministico e MariaDB non lo ammette lì.
    /// </summary>
    public DateOnly FlownDay { get; set; }

    /// <summary>Quanto la proposta automatica del volo somiglia alla leg (§7.2).</summary>
    public decimal? MatchQuality { get; set; }

    /// <summary>Nessuna sessione del tracker corrispondeva: va in cima alla coda.</summary>
    public bool IsUnmatched { get; set; }

    /// <summary>Volata in più tratte (ADR-042). La coda deve vederlo subito.</summary>
    public bool IsDiverted { get; set; }

    // Orari completi di data: un volo scavalca la mezzanotte. Con una diversion
    // sono il PRIMO decollo e l'ULTIMO atterraggio; le tratte stanno in
    // pirep_flight.
    public DateTime? TofDeclared { get; set; }
    public DateTime? LdgDeclared { get; set; }
    public DateTime? TofTracker { get; set; }
    public DateTime? LdgTracker { get; set; }

    /// <summary>L'unico campo libero superstite del modulo (§7.2.3).</summary>
    public string? Notes { get; set; }

    // ─── Presa in carico: il lease di §7.6 ───────────────────────────────────

    public int? AssignedToVid { get; set; }
    public DateTime? AssignedAt { get; set; }
    public DateTime? LockExpiresAt { get; set; }

    /// <summary>
    /// Il token del lease. È un <see cref="Guid"/> e non una stringa perché la
    /// colonna è <c>CHAR(36)</c>: Pomelo riserva quel tipo ai GUID, e mapparci
    /// sopra una stringa non fallisce alla query — <b>impedisce di costruire il
    /// modello</b>, cioè fa cadere tutto all'avvio.
    /// </summary>
    public Guid? LockToken { get; set; }

    // ─── Decisione ───────────────────────────────────────────────────────────

    public int? DecidedByVid { get; set; }
    public DateTime? DecidedAt { get; set; }
    public string? DecisionComment { get; set; }

    public int? PointsAwarded { get; set; }
    public string? PointsFormulaJson { get; set; }

    /// <summary>
    /// La versione del ruleset con cui il PIREP è giudicato, congelata alla
    /// presa in carico: è ciò che rende difendibile «nessuna deroga» (§11.4).
    /// </summary>
    public int? RulesetVersionId { get; set; }

    public DateTime? FeedbackSentAt { get; set; }

    public int RowVersion { get; set; }
}

/// <summary>I valori che <c>ck_pirep_status</c> ammette.</summary>
public static class PirepStatuses
{
    public const string Submitted = "submitted";
    public const string AutoChecking = "auto_checking";
    public const string ReadyForReview = "ready_for_review";
    public const string InReview = "in_review";
    public const string Accepted = "accepted";

    /// <summary>
    /// ⚠️ È il terzo esito della validazione, ed è quello di cui il progetto
    /// non sa ancora dire come si esce (rilievo B1). Sui dati veri di HQ vale
    /// 2 casi su 6.975.
    /// </summary>
    public const string ToModify = "to_modify";

    public const string Rejected = "rejected";
    public const string Withdrawn = "withdrawn";
}

/// <summary>
/// Un passaggio di stato del PIREP. Non si sovrascrive niente: la storia
/// decisionale è la sola difesa quando un pilota chiede conto di un rigetto
/// (§3.13).
/// </summary>
public sealed class PirepTransition
{
    public long Id { get; init; }
    public required int PirepId { get; init; }

    public string? FromStatus { get; init; }
    public required string ToStatus { get; init; }

    /// <summary>Chi l'ha fatto. <c>null</c> quando l'ha fatto il sistema.</summary>
    public int? ActorVid { get; init; }

    public string? Reason { get; init; }

    /// <summary>
    /// <see cref="TransitionChannels"/>. Il ricorso arriva per mail, fuori dal
    /// sistema (ADR-034): registrare il canale è ciò che permette di
    /// <b>contare</b> le revisioni invece di stimarle.
    /// </summary>
    public string Channel { get; init; } = TransitionChannels.Portal;

    public DateTime At { get; init; }
}

/// <summary>I valori che <c>ck_pt_channel</c> ammette.</summary>
public static class TransitionChannels
{
    public const string Portal = "portal";
    public const string Email = "email";
    public const string System = "system";
}
