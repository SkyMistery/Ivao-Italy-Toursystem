namespace TourSystem.Application.Authoring;

/// <summary>
/// Dove sta una cosa nel foglio. Serve a una cosa sola, ma decisiva: quando
/// l'importazione si lamenta, deve dire <b>quale cella</b> — non «errore nella
/// riga 3 dei tour».
/// </summary>
public sealed record WorkbookLocation(string Sheet, int Row, string? Column = null)
{
    public override string ToString() =>
        Column is null ? $"{Sheet}!riga {Row}" : $"{Sheet}!{Column}{Row}";
}

/// <summary>Un problema trovato leggendo il file, con il punto esatto in cui sta.</summary>
public sealed record WorkbookIssue(WorkbookLocation Where, string Message)
{
    public override string ToString() => $"{Where}: {Message}";
}

/// <summary>
/// Il foglio <c>Stagione</c>: una riga sola, il contenitore dei tour.
/// I parametri di divisione non stanno qui (ADR-050).
/// </summary>
public sealed record SeasonSheet(string? DivisionCode, string? Year, string? Name);

/// <summary>
/// Una riga del foglio <c>Tour</c>, <b>come è scritta</b>. Tutto è testo di
/// proposito: l'interpretazione — e quindi il messaggio d'errore comprensibile —
/// viene dopo, in un passaggio che sa dire perché un valore non va bene.
/// </summary>
public sealed record TourRow(
    WorkbookLocation Where,
    string? TourSlug,
    string? ParentTourSlug,
    string? RequiredSubtours,
    string? Name,
    string? Category,
    string? StartsOn,
    string? EndsOn,
    string? GenerationMode,
    string? LegOrder,
    string? LegChaining,
    string? Hubs,
    string? StartAtHub,
    string? ReturnToHub,
    string? CompletionMode,
    string? RequiredLegs,
    string? RequiredNm,
    string? RotationOrder,
    string? RotationAtomicity,
    string? WithinRotationOrder,
    string? MaxRotationSpanHours,
    string? DailyLimitTour,
    string? ReportDeadlineDays,
    string? ReportDeadlineMode,
    string? RejectGraceMinutes,
    string? AllowDiversion,
    string? DiversionMaxGapHours,
    string? FlightRules,
    string? CallsignPattern,
    string? DefaultAircraft,
    string? AllowedWtc,
    string? MaxAltitudeFt,
    string? RequiredAlternate,
    string? PointsPerLeg,
    string? AwardName,
    string? Description,
    string? Notes);

/// <summary>
/// Una riga del foglio <c>Leg</c>. Distanza e durata stimata non ci sono: le
/// calcola il sistema (ADR-050), e chiederle a chi compila è chiedergli di
/// sbagliare.
/// </summary>
public sealed record LegRow(
    WorkbookLocation Where,
    string? TourSlug,
    string? LegNo,
    string? RotationCode,
    string? SeqInRotation,
    string? Title,
    string? DepIcao,
    string? ArrIcao,
    string? PrescribedRoute,
    string? WindowFrom,
    string? WindowTo,
    string? Points,
    string? Aircraft,
    string? Manoeuvres,
    string? Notes);

public sealed record RotationRow(
    WorkbookLocation Where,
    string? TourSlug,
    string? RotationCode,
    string? Name,
    string? HubIcao,
    string? SameDay,
    string? MinLegs,
    string? Notes);

/// <summary>
/// Una riga del foglio <c>Manovre</c>: la traduzione fra il codice breve che il
/// tour manager scrive nelle leg e uno dei sei tipi che il database ammette.
/// </summary>
public sealed record ManoeuvreRow(
    WorkbookLocation Where,
    string? Code,
    string? Type,
    string? Name,
    string? AirportIcao,
    string? Runway,
    string? ApproachKind,
    string? Count,
    string? Severity);

public sealed record RuleRow(
    WorkbookLocation Where,
    string? Scope,
    string? TourSlug,
    string? CheckCode,
    string? Enabled,
    string? OnFail,
    string? Parameter,
    string? Value,
    string? Notes);

/// <summary>
/// Il contenuto di un file di stagione, letto e basta: nessuna validazione di
/// merito, nessuna traduzione verso il modello di dominio. Serve a separare
/// «non riesco a leggere il file» da «il file dice una cosa che non si può
/// fare», che sono due errori diversi e vanno detti in due modi diversi.
/// </summary>
public sealed record SeasonWorkbook(
    SeasonSheet? Season,
    IReadOnlyList<TourRow> Tours,
    IReadOnlyList<LegRow> Legs,
    IReadOnlyList<RotationRow> Rotations,
    IReadOnlyList<ManoeuvreRow> Manoeuvres,
    IReadOnlyList<RuleRow> Rules,
    IReadOnlyList<WorkbookIssue> Issues)
{
    public bool IsReadable => Issues.Count == 0;
}
