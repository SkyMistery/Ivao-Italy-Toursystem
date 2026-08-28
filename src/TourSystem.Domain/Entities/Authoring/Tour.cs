namespace TourSystem.Domain.Entities.Authoring;

/// <summary>
/// Un tour. La <b>forma</b> del tour — ordine delle leg, concatenamento,
/// completamento, rotazioni — sta in colonne vere e <b>non</b> nel ruleset
/// (§5.2): è struttura, non regolamento, e su di essa si interroga.
/// </summary>
public sealed class Tour
{
    public int Id { get; init; }
    public required int DivisionId { get; init; }
    public required int SeasonId { get; init; }
    public int? CategoryId { get; set; }

    /// <summary>Riusabile fra stagioni: l'unicità è <c>(divisione, stagione, slug)</c>.</summary>
    public required string Slug { get; set; }

    public required string Name { get; set; }

    /// <summary><see cref="TourStatuses"/>.</summary>
    public string Status { get; set; } = TourStatuses.Draft;

    // ─── Subtour: un solo livello (ADR-032) ──────────────────────────────────

    /// <summary><see cref="TourKinds"/>. Un <c>container</c> non ha leg proprie.</summary>
    public string Kind { get; set; } = TourKinds.Standalone;

    /// <summary>Il padre, che la chiave esterna obbliga a essere un contenitore.</summary>
    public int? ParentTourId { get; set; }

    /// <summary>
    /// Quanti subtour servono per l'award del padre. Si scrive solo sul
    /// contenitore, ed è sempre esplicito.
    /// ⚠️ Che non superi il numero dei figli lo deve controllare la
    /// pubblicazione: il database non può (§11bis, regola 2).
    /// </summary>
    public int? RequiredSubtours { get; set; }

    // ─── Forma del tour ──────────────────────────────────────────────────────

    /// <summary><c>sequential</c> · <c>free</c>.</summary>
    public string LegOrder { get; set; } = "sequential";

    /// <summary><c>linked</c> — l'arrivo della leg N è la partenza della N+1 — oppure <c>unlinked</c>.</summary>
    public string LegChaining { get; set; } = "linked";

    /// <summary><c>all</c> · <c>any_n</c> · <c>distance</c>.</summary>
    public string CompletionMode { get; set; } = "all";

    public int? RequiredLegs { get; set; }

    /// <summary>
    /// Il traguardo in miglia, solo con <c>completion_mode = distance</c>
    /// (ADR-043). Si contano le GCD delle leg, non le miglia volate.
    /// </summary>
    public int? RequiredNm { get; set; }

    /// <summary><c>authored</c> · <c>pilot_life</c> (ADR-043).</summary>
    public string GenerationMode { get; set; } = "authored";

    public string? RotationOrder { get; set; }
    public string? RotationAtomicity { get; set; }
    public string? WithinRotationOrder { get; set; }
    public bool StartAtHub { get; set; }
    public bool ReturnToHub { get; set; }
    public int? MaxRotationSpanHours { get; set; }

    /// <summary>Tetti giornalieri misti (ADR-023). Payload opaco.</summary>
    public string? DailyLimitsJson { get; set; }

    public int RejectGraceMinutes { get; set; } = 720;

    // ─── Diversion (ADR-042) ─────────────────────────────────────────────────

    public bool AllowDiversion { get; set; } = true;
    public int DiversionMaxGapHours { get; set; } = 168;

    // ─── Scadenze, periodo, ritenzione ───────────────────────────────────────

    public int ReportDeadlineDays { get; set; } = 7;

    /// <summary><c>warn</c> · <c>block</c>.</summary>
    public string ReportDeadlineMode { get; set; } = "warn";

    /// <summary>ADR-039: valorizzata se il tour attraversa due stagioni.</summary>
    public int? EndSeasonId { get; set; }

    /// <summary>ADR-041: NULL = vale la regola di divisione.</summary>
    public int? RetentionMonths { get; set; }

    public DateOnly StartsOn { get; set; }
    public DateOnly EndsOn { get; set; }
    public DateTime? PublishAt { get; set; }
    public string? BannerPath { get; set; }

    // ─── Regolamento ─────────────────────────────────────────────────────────

    public int? RulesetId { get; set; }

    /// <summary>NULL = segue la versione corrente; valorizzato = congelato (ADR-015).</summary>
    public int? PinnedRulesetVersionId { get; set; }

    public int? ClonedFromTourId { get; set; }

    // ─── Tracciamento del workflow ───────────────────────────────────────────

    public int? CreatedBy { get; init; }
    public int? ReviewedBy { get; set; }
    public DateTime? ReviewedAt { get; set; }
    public int? PublishedBy { get; set; }
    public DateTime? PublishedAt { get; set; }

    /// <summary>Concorrenza ottimistica: due tour manager sullo stesso tour.</summary>
    public int RowVersion { get; set; }
}

public static class TourStatuses
{
    public const string Draft = "draft";
    public const string Review = "review";
    public const string Scheduled = "scheduled";
    public const string Published = "published";
    public const string Running = "running";
    public const string Closed = "closed";
    public const string Archived = "archived";
    public const string Suspended = "suspended";
}

public static class TourKinds
{
    public const string Standalone = "standalone";

    /// <summary>
    /// Non ha leg proprie: raccoglie subtour.
    /// ⚠️ Almeno due, e il database non lo impone (§11bis, regola 1).
    /// </summary>
    public const string Container = "container";

    public const string Subtour = "subtour";
}

/// <summary>
/// Il testo di un tour in una lingua. ⚠️ Senza la versione inglese il tour non è
/// pubblicabile (§9.6 e §11bis, regola 7): il fallback cadrebbe nel vuoto.
/// </summary>
public sealed class TourTranslation
{
    public required int TourId { get; init; }
    public required string Lang { get; init; }
    public string? Subtitle { get; set; }
    public string? DescriptionHtml { get; set; }
    public string? RulesHtml { get; set; }
    public int Version { get; set; } = 1;
    public DateTime UpdatedAt { get; set; }
}

/// <summary>Un hub del tour, per il concatenamento e per le rotazioni.</summary>
public sealed class TourHub
{
    public required int TourId { get; init; }
    public required string Icao { get; init; }
}

/// <summary>La flotta di default del tour: tipi ICAO ammessi salvo diverso avviso della leg.</summary>
public sealed class TourDefaultFleet
{
    public required int TourId { get; init; }
    public required string IcaoType { get; init; }
}

/// <summary>
/// Vincolo di callsign a livello di tour. Il <c>deny</c> esiste davvero: il
/// Vintage Jet vieta quattro callsign Itavia di voli con incidenti mortali.
/// </summary>
public sealed class TourCallsignRule
{
    public required int TourId { get; init; }
    public required string Pattern { get; init; }

    /// <summary><c>allow</c> · <c>deny</c>.</summary>
    public required string Mode { get; init; }
}
