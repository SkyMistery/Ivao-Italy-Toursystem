using TourSystem.Domain.Entities.Authoring;

namespace TourSystem.Application.Authoring;

/// <summary>Quanto è grave un problema trovato in un file di stagione.</summary>
public enum IssueSeverity
{
    /// <summary>Si può importare lo stesso, ma qualcuno deve saperlo.</summary>
    Warning,

    /// <summary>Non si importa: il file dice una cosa che non si può fare.</summary>
    Error,
}

/// <summary>
/// Un tour come lo descrive il file, già interpretato e controllato, ma non
/// ancora scritto. Le relazioni sono ancora <b>per slug</b>: gli id non esistono
/// finché non si scrive.
/// </summary>
public sealed record PlannedTour(
    WorkbookLocation Where,
    string Slug,
    string? ParentSlug,
    string Kind,
    int? RequiredSubtours,
    string Name,
    string? Category,
    DateOnly StartsOn,
    DateOnly EndsOn,
    string GenerationMode,
    string LegOrder,
    string LegChaining,
    IReadOnlyList<string> Hubs,
    bool StartAtHub,
    bool ReturnToHub,
    string CompletionMode,
    int? RequiredLegs,
    int? RequiredNm,
    int ReportDeadlineDays,
    string ReportDeadlineMode,
    int RejectGraceMinutes,
    bool AllowDiversion,
    int DiversionMaxGapHours,
    string? CallsignPattern,
    IReadOnlyList<string> DefaultFleet,
    bool RequiredAlternate,
    int PointsPerLeg,
    string? AwardName,
    string? Description,
    string? Notes);

/// <summary>
/// Una leg già interpretata. La <see cref="DistanceNm"/> è <b>calcolata</b>
/// dalle coordinate degli aeroporti: nessuno la scrive (ADR-050).
/// </summary>
public sealed record PlannedLeg(
    WorkbookLocation Where,
    string TourSlug,
    int LegNo,
    string? RotationCode,
    int? SeqInRotation,
    string? Title,
    string DepIcao,
    string ArrIcao,
    string? PrescribedRoute,
    DateTime? WindowFrom,
    DateTime? WindowTo,
    int Points,
    IReadOnlyList<string> Aircraft,
    IReadOnlyList<PlannedManoeuvre> Manoeuvres,
    decimal? DistanceNm,
    string? Notes);

/// <summary>Una manovra già risolta dal codice breve al tipo che il database ammette.</summary>
public sealed record PlannedManoeuvre(
    int Seq,
    string Type,
    string? AirportIcao,
    string? Runway,
    string? ApproachKind,
    int Count,
    string Severity);

public sealed record PlannedRotation(
    WorkbookLocation Where,
    string TourSlug,
    string Code,
    int Seq,
    string? Name);

/// <summary>
/// Una stagione intera, letta da un file e pronta da confrontare con quello che
/// c'è nel database. Se ci sono errori il piano non esiste: si mostrano i
/// problemi e non si scrive niente.
/// </summary>
public sealed record SeasonPlan(
    string DivisionCode,
    short Year,
    string Name,
    IReadOnlyList<PlannedTour> Tours,
    IReadOnlyList<PlannedLeg> Legs,
    IReadOnlyList<PlannedRotation> Rotations);

/// <summary>L'esito dell'interpretazione: o un piano, o i motivi per cui non c'è.</summary>
public sealed record SeasonPlanResult(SeasonPlan? Plan, IReadOnlyList<PlanIssue> Issues)
{
    public bool HasErrors => Issues.Any(i => i.Severity == IssueSeverity.Error);
}

/// <summary>Un problema, con la cella e la gravità.</summary>
public sealed record PlanIssue(WorkbookLocation Where, string Message, IssueSeverity Severity)
{
    public static PlanIssue Error(WorkbookLocation where, string message) =>
        new(where, message, IssueSeverity.Error);

    public static PlanIssue Warning(WorkbookLocation where, string message) =>
        new(where, message, IssueSeverity.Warning);

    public override string ToString() =>
        $"{(Severity == IssueSeverity.Error ? "errore" : "avviso")} — {Where}: {Message}";
}

/// <summary>
/// Il minimo che serve per validare un file: sapere se un ICAO esiste e dov'è.
/// È una porta e non una query perché l'interpretazione dev'essere provabile
/// senza database.
/// </summary>
public interface IAirportLookup
{
    bool TryGetPosition(string icao, out GeoPoint position);
}

/// <summary>I valori ammessi, presi dai CHECK dello schema — non reinventati qui.</summary>
public static class AuthoringVocabulary
{
    public static readonly string[] LegOrders = ["sequential", "free"];
    public static readonly string[] LegChainings = ["linked", "unlinked"];
    public static readonly string[] CompletionModes = ["all", "any_n", "distance"];
    public static readonly string[] GenerationModes = ["authored", "pilot_life"];
    public static readonly string[] DeadlineModes = ["warn", "block"];
    public static readonly string[] Severities = ["info", "warning", "fail"];

    public static readonly string[] ManoeuvreTypeNames =
    [
        ManoeuvreTypes.Approach, ManoeuvreTypes.GoAround, ManoeuvreTypes.TouchAndGo,
        ManoeuvreTypes.FullStop, ManoeuvreTypes.LowPass, ManoeuvreTypes.Circuit,
    ];
}
