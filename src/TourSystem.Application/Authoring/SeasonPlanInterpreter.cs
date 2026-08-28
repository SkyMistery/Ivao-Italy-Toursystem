using System.Globalization;
using TourSystem.Domain.Entities.Authoring;

namespace TourSystem.Application.Authoring;

/// <summary>
/// Trasforma quello che c'è scritto nel file in un piano di stagione, e dice
/// tutto quello che non va <b>prima</b> che qualcosa venga scritto.
/// <para>
/// È qui che vive la «validazione in scrittura» di F1, e con lei le regole che
/// il database non può imporre (§11bis): un contenitore con un figlio solo, un
/// <c>required_subtours</c> più grande del numero dei figli, un subtour volabile
/// quando il padre è chiuso. Ognuna di quelle, se passa, produce dati coerenti
/// per il database e sbagliati per le persone.
/// </para>
/// <para>
/// Raccoglie <b>tutti</b> i problemi invece di fermarsi al primo: chi ha
/// compilato trecento righe ha diritto di sapere tutto in una volta.
/// </para>
/// </summary>
public sealed class SeasonPlanInterpreter(IAirportLookup airports)
{
    public SeasonPlanResult Interpret(SeasonWorkbook workbook, string expectedDivisionCode)
    {
        ArgumentNullException.ThrowIfNull(workbook);

        var issues = new List<PlanIssue>();

        foreach (var issue in workbook.Issues)
        {
            issues.Add(PlanIssue.Error(issue.Where, issue.Message));
        }

        var season = InterpretSeason(workbook.Season, expectedDivisionCode, issues);
        var manoeuvres = InterpretManoeuvreCatalogue(workbook, issues);
        var tours = InterpretTours(workbook, issues);
        var rotations = InterpretRotations(workbook, tours, issues);
        var legs = InterpretLegs(workbook, tours, rotations, manoeuvres, issues);

        CheckSubtourRules(tours, issues);
        CheckLegNumbering(tours, legs, issues);
        CheckDistanceCompletion(tours, legs, issues);

        var hasErrors = issues.Any(i => i.Severity == IssueSeverity.Error);

        return new SeasonPlanResult(
            hasErrors || season is null
                ? null
                : new SeasonPlan(season.Value.Code, season.Value.Year, season.Value.Name,
                    tours.Values.ToList(), legs, rotations.Values.ToList()),
            issues);
    }

    // ─── Stagione ────────────────────────────────────────────────────────────

    private static (string Code, short Year, string Name)? InterpretSeason(
        SeasonSheet? sheet, string expectedDivisionCode, List<PlanIssue> issues)
    {
        var where = new WorkbookLocation("Stagione", 0);

        if (sheet is null)
        {
            return null;
        }

        if (string.IsNullOrWhiteSpace(sheet.DivisionCode))
        {
            issues.Add(PlanIssue.Error(where, "manca il codice della divisione."));
            return null;
        }

        if (!string.Equals(sheet.DivisionCode, expectedDivisionCode, StringComparison.OrdinalIgnoreCase))
        {
            // Importare la stagione di un'altra divisione e' l'errore che nessuno
            // si aspetta e che nessuno vede finche' non e' tardi.
            issues.Add(PlanIssue.Error(where,
                $"il file e' della divisione '{sheet.DivisionCode}', questa istanza e' "
                + $"'{expectedDivisionCode}'."));
            return null;
        }

        if (!short.TryParse(sheet.Year, NumberStyles.Integer, CultureInfo.InvariantCulture, out var year)
            || year is < 2000 or > 2100)
        {
            issues.Add(PlanIssue.Error(where, $"anno non valido: '{sheet.Year}'."));
            return null;
        }

        var name = string.IsNullOrWhiteSpace(sheet.Name)
            ? year.ToString(CultureInfo.InvariantCulture)
            : sheet.Name;

        return (sheet.DivisionCode.ToUpperInvariant(), year, name);
    }

    // ─── Manovre ─────────────────────────────────────────────────────────────

    private static Dictionary<string, PlannedManoeuvre> InterpretManoeuvreCatalogue(
        SeasonWorkbook workbook, List<PlanIssue> issues)
    {
        var catalogue = new Dictionary<string, PlannedManoeuvre>(StringComparer.OrdinalIgnoreCase);

        foreach (var row in workbook.Manoeuvres)
        {
            if (string.IsNullOrWhiteSpace(row.Code))
            {
                issues.Add(PlanIssue.Error(row.Where, "manca il codice della manovra."));
                continue;
            }

            var type = row.Type?.Trim().ToLowerInvariant();
            if (type is null || !AuthoringVocabulary.ManoeuvreTypeNames.Contains(type, StringComparer.Ordinal))
            {
                issues.Add(PlanIssue.Error(row.Where,
                    $"tipo di manovra sconosciuto: '{row.Type}'. Ammessi: "
                    + string.Join(", ", AuthoringVocabulary.ManoeuvreTypeNames) + "."));
                continue;
            }

            var severity = row.Severity?.Trim().ToLowerInvariant() ?? "warning";
            if (!AuthoringVocabulary.Severities.Contains(severity, StringComparer.Ordinal))
            {
                issues.Add(PlanIssue.Error(row.Where, $"gravita' sconosciuta: '{row.Severity}'."));
                continue;
            }

            var count = ParseInt(row.Count, row.Where, "count", issues, fallback: 1);

            if (!catalogue.TryAdd(row.Code.Trim(), new PlannedManoeuvre(
                    0, type, Clean(row.AirportIcao), Clean(row.Runway),
                    Clean(row.ApproachKind), count ?? 1, severity)))
            {
                issues.Add(PlanIssue.Error(row.Where, $"il codice '{row.Code}' compare due volte."));
            }
        }

        return catalogue;
    }

    // ─── Tour ────────────────────────────────────────────────────────────────

    private Dictionary<string, PlannedTour> InterpretTours(
        SeasonWorkbook workbook, List<PlanIssue> issues)
    {
        var tours = new Dictionary<string, PlannedTour>(StringComparer.OrdinalIgnoreCase);

        foreach (var row in workbook.Tours)
        {
            if (string.IsNullOrWhiteSpace(row.TourSlug))
            {
                issues.Add(PlanIssue.Error(row.Where, "manca lo slug del tour."));
                continue;
            }

            var slug = row.TourSlug.Trim();

            if (string.IsNullOrWhiteSpace(row.Name))
            {
                issues.Add(PlanIssue.Error(row.Where, $"il tour '{slug}' non ha un nome."));
                continue;
            }

            var starts = ParseDate(row.StartsOn, row.Where, "starts_on", issues);
            var ends = ParseDate(row.EndsOn, row.Where, "ends_on", issues);

            if (starts is null || ends is null)
            {
                continue;
            }

            if (ends < starts)
            {
                issues.Add(PlanIssue.Error(row.Where,
                    $"il tour '{slug}' finisce ({ends}) prima di cominciare ({starts})."));
                continue;
            }

            var legOrder = ParseEnum(row.LegOrder, AuthoringVocabulary.LegOrders,
                "leg_order", row.Where, issues, "sequential");
            var chaining = ParseEnum(row.LegChaining, AuthoringVocabulary.LegChainings,
                "leg_chaining", row.Where, issues, "linked");
            var completion = ParseEnum(row.CompletionMode, AuthoringVocabulary.CompletionModes,
                "completion_mode", row.Where, issues, "all");
            var generation = ParseEnum(row.GenerationMode, AuthoringVocabulary.GenerationModes,
                "generation_mode", row.Where, issues, "authored");
            var deadlineMode = ParseEnum(row.ReportDeadlineMode, AuthoringVocabulary.DeadlineModes,
                "report_deadline_mode", row.Where, issues, "warn");

            var requiredLegs = ParseInt(row.RequiredLegs, row.Where, "required_legs", issues);
            var requiredNm = ParseInt(row.RequiredNm, row.Where, "required_nm", issues);
            var requiredSubtours = ParseInt(row.RequiredSubtours, row.Where, "required_subtours", issues);

            // Che tipo di tour sia si decide qui, perche' due delle regole qui
            // sotto valgono solo per i contenitori.
            var parent = Clean(row.ParentTourSlug);
            var kind = parent is not null
                ? TourKinds.Subtour
                : requiredSubtours is not null ? TourKinds.Container : TourKinds.Standalone;

            // I vincoli che il database impone con ck_tour_nm e ck_tour_cont_nul:
            // dirli qui serve a spiegarli, non a sostituirli.
            if (completion == "distance" && requiredNm is null or <= 0)
            {
                issues.Add(PlanIssue.Error(row.Where,
                    $"il tour '{slug}' si completa a miglia ma non dice quante (required_nm)."));
            }

            if (completion != "distance" && requiredNm is not null)
            {
                issues.Add(PlanIssue.Error(row.Where,
                    $"il tour '{slug}' indica required_nm ma non si completa a miglia."));
            }

            // ⚠️ Il contenitore e' l'eccezione, e non e' un dettaglio: si completa
            // a SUBTOUR, quindi la sua «n» e' required_subtours e il database gli
            // VIETA required_legs (ck_tour_cont_nul), mentre gli impone
            // completion_mode = 'any_n' (ck_tour_cont_any). Pretendere qui
            // required_legs rendeva il contenitore impossibile da importare: le
            // due regole non si potevano soddisfare insieme.
            if (completion == "any_n" && kind != TourKinds.Container && requiredLegs is null or <= 0)
            {
                issues.Add(PlanIssue.Error(row.Where,
                    $"il tour '{slug}' si completa con un numero di leg ma non dice quante."));
            }

            if (kind == TourKinds.Container && requiredLegs is not null)
            {
                issues.Add(PlanIssue.Error(row.Where,
                    $"il contenitore '{slug}' indica required_legs: un contenitore non ha leg "
                    + "proprie, e quante ne servono si dice con required_subtours."));
            }

            if (generation == "pilot_life" && legOrder != "free")
            {
                issues.Add(PlanIssue.Error(row.Where,
                    $"il tour '{slug}' e' un pool (pilot_life): leg_order dev'essere 'free'."));
            }

            var hubs = SplitList(row.Hubs)
                .Select(h => h.ToUpperInvariant())
                .Where(h => CheckIcao(h, row.Where, "hubs", issues))
                .ToList();

            var tour = new PlannedTour(
                row.Where, slug, parent, kind, requiredSubtours, row.Name.Trim(),
                Clean(row.Category), starts.Value, ends.Value,
                generation, legOrder, chaining, hubs,
                ParseBool(row.StartAtHub) ?? false, ParseBool(row.ReturnToHub) ?? false,
                completion, requiredLegs, requiredNm,
                ParseInt(row.ReportDeadlineDays, row.Where, "report_deadline_days", issues) ?? 7,
                deadlineMode,
                ParseInt(row.RejectGraceMinutes, row.Where, "reject_grace_minutes", issues) ?? 720,
                ParseBool(row.AllowDiversion) ?? true,
                ParseInt(row.DiversionMaxGapHours, row.Where, "diversion_max_gap_hours", issues) ?? 168,
                Clean(row.CallsignPattern),
                SplitList(row.DefaultAircraft).Select(a => a.ToUpperInvariant()).ToList(),
                ParseBool(row.RequiredAlternate) ?? false,
                ParseInt(row.PointsPerLeg, row.Where, "points_per_leg", issues) ?? 0,
                Clean(row.AwardName), Clean(row.Description), Clean(row.Notes));

            if (!tours.TryAdd(slug, tour))
            {
                issues.Add(PlanIssue.Error(row.Where, $"lo slug '{slug}' compare due volte."));
            }
        }

        return tours;
    }

    /// <summary>Le regole 1, 2 e 3 di §11bis: quelle che il database non può imporre.</summary>
    private static void CheckSubtourRules(
        Dictionary<string, PlannedTour> tours, List<PlanIssue> issues)
    {
        foreach (var tour in tours.Values.Where(t => t.Kind == TourKinds.Subtour))
        {
            if (tour.ParentSlug is null || !tours.TryGetValue(tour.ParentSlug, out var parent))
            {
                issues.Add(PlanIssue.Error(tour.Where,
                    $"il subtour '{tour.Slug}' indica un padre che non c'e': '{tour.ParentSlug}'."));
                continue;
            }

            if (parent.Kind != TourKinds.Container)
            {
                issues.Add(PlanIssue.Error(tour.Where,
                    $"'{parent.Slug}' non e' un contenitore: per esserlo deve dichiarare "
                    + "required_subtours."));
            }

            // §11bis regola 3: un subtour volabile quando il padre e' chiuso e'
            // un tour che il pilota non puo' finire.
            if (tour.StartsOn < parent.StartsOn || tour.EndsOn > parent.EndsOn)
            {
                issues.Add(PlanIssue.Error(tour.Where,
                    $"il subtour '{tour.Slug}' ({tour.StartsOn}…{tour.EndsOn}) esce dal periodo "
                    + $"del padre '{parent.Slug}' ({parent.StartsOn}…{parent.EndsOn})."));
            }
        }

        foreach (var container in tours.Values.Where(t => t.Kind == TourKinds.Container))
        {
            var children = tours.Values.Count(t =>
                string.Equals(t.ParentSlug, container.Slug, StringComparison.OrdinalIgnoreCase));

            // §11bis regola 1: un contenitore con un figlio solo e' un tour travestito.
            if (children < 2)
            {
                issues.Add(PlanIssue.Error(container.Where,
                    $"il contenitore '{container.Slug}' ha {children} subtour: ne servono almeno due."));
            }

            // §11bis regola 2: un tour che nessuno puo' completare.
            if (container.RequiredSubtours > children)
            {
                issues.Add(PlanIssue.Error(container.Where,
                    $"'{container.Slug}' ne chiede {container.RequiredSubtours} ma ha {children} subtour: "
                    + "nessuno potrebbe completarlo."));
            }
        }
    }

    // ─── Rotazioni ───────────────────────────────────────────────────────────

    private static Dictionary<(string Tour, string Code), PlannedRotation> InterpretRotations(
        SeasonWorkbook workbook, Dictionary<string, PlannedTour> tours, List<PlanIssue> issues)
    {
        var rotations = new Dictionary<(string, string), PlannedRotation>();
        var seq = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

        foreach (var row in workbook.Rotations)
        {
            var slug = Clean(row.TourSlug);
            var code = Clean(row.RotationCode);

            if (slug is null || code is null)
            {
                issues.Add(PlanIssue.Error(row.Where, "una rotazione vuole il tour e il codice."));
                continue;
            }

            if (!tours.ContainsKey(slug))
            {
                issues.Add(PlanIssue.Error(row.Where, $"la rotazione punta a un tour che non c'e': '{slug}'."));
                continue;
            }

            seq[slug] = seq.GetValueOrDefault(slug) + 1;

            if (!rotations.TryAdd((slug, code),
                    new PlannedRotation(row.Where, slug, code, seq[slug], Clean(row.Name))))
            {
                issues.Add(PlanIssue.Error(row.Where,
                    $"la rotazione '{code}' compare due volte sul tour '{slug}'."));
            }
        }

        return rotations;
    }

    // ─── Leg ─────────────────────────────────────────────────────────────────

    private List<PlannedLeg> InterpretLegs(
        SeasonWorkbook workbook,
        Dictionary<string, PlannedTour> tours,
        Dictionary<(string Tour, string Code), PlannedRotation> rotations,
        Dictionary<string, PlannedManoeuvre> manoeuvres,
        List<PlanIssue> issues)
    {
        var legs = new List<PlannedLeg>();

        foreach (var row in workbook.Legs)
        {
            var slug = Clean(row.TourSlug);
            if (slug is null || !tours.TryGetValue(slug, out var tour))
            {
                issues.Add(PlanIssue.Error(row.Where,
                    $"la leg punta a un tour che non c'e' nel foglio Tour: '{row.TourSlug}'."));
                continue;
            }

            // §5.2bis: un contenitore non ha leg proprie, e la chiave esterna
            // composita dello schema lo rifiuterebbe comunque.
            if (tour.Kind == TourKinds.Container)
            {
                issues.Add(PlanIssue.Error(row.Where,
                    $"'{slug}' e' un contenitore: le leg vanno sui suoi subtour, non su di lui."));
                continue;
            }

            var legNo = ParseInt(row.LegNo, row.Where, "leg_no", issues);
            if (legNo is null or <= 0)
            {
                issues.Add(PlanIssue.Error(row.Where, "leg_no dev'essere un numero maggiore di zero."));
                continue;
            }

            var dep = Clean(row.DepIcao)?.ToUpperInvariant();
            var arr = Clean(row.ArrIcao)?.ToUpperInvariant();

            if (dep is null || arr is null)
            {
                issues.Add(PlanIssue.Error(row.Where, "una leg vuole partenza e arrivo."));
                continue;
            }

            var depOk = CheckIcao(dep, row.Where, "dep_icao", issues);
            var arrOk = CheckIcao(arr, row.Where, "arr_icao", issues);

            decimal? distance = null;
            if (depOk && arrOk
                && airports.TryGetPosition(dep, out var from)
                && airports.TryGetPosition(arr, out var to))
            {
                distance = GreatCircle.DistanceNmRounded(from, to);
            }

            var from2 = ParseDateTime(row.WindowFrom, row.Where, "window_from", issues);
            var to2 = ParseDateTime(row.WindowTo, row.Where, "window_to", issues);

            if (from2 is not null && to2 is not null && to2 < from2)
            {
                issues.Add(PlanIssue.Error(row.Where, "la finestra della leg finisce prima di cominciare."));
            }

            CheckWindowInsideTour(tour, from2, to2, row.Where, issues);

            var rotationCode = Clean(row.RotationCode);
            if (rotationCode is not null && !rotations.ContainsKey((slug, rotationCode)))
            {
                // Non e' un errore: il foglio Rotazioni e' facoltativo, e le
                // rotazioni si deducono dai codici scritti sulle leg.
                issues.Add(PlanIssue.Warning(row.Where,
                    $"la rotazione '{rotationCode}' non e' descritta nel foglio Rotazioni: "
                    + "verra' creata senza nome."));
            }

            legs.Add(new PlannedLeg(
                row.Where, slug, legNo.Value, rotationCode,
                ParseInt(row.SeqInRotation, row.Where, "seq_in_rotation", issues),
                Clean(row.Title), dep, arr, Clean(row.PrescribedRoute),
                from2, to2,
                ParseInt(row.Points, row.Where, "points", issues) ?? tour.PointsPerLeg,
                SplitList(row.Aircraft).Select(a => a.ToUpperInvariant()).ToList(),
                ResolveManoeuvres(row, manoeuvres, issues),
                distance, Clean(row.Notes)));
        }

        return legs;
    }

    private static void CheckWindowInsideTour(
        PlannedTour tour, DateTime? from, DateTime? to, WorkbookLocation where, List<PlanIssue> issues)
    {
        var start = tour.StartsOn.ToDateTime(TimeOnly.MinValue);
        var end = tour.EndsOn.ToDateTime(TimeOnly.MaxValue);

        // Ogni estremo dentro il periodo, non solo dalla parte giusta del
        // proprio confine: una finestra tutta successiva alla fine del tour
        // passava il controllo e non era volabile da nessuno.
        if (Outside(from, start, end) || Outside(to, start, end))
        {
            issues.Add(PlanIssue.Error(where,
                $"la finestra della leg esce dal periodo del tour '{tour.Slug}' "
                + $"({tour.StartsOn}…{tour.EndsOn})."));
        }
    }

    private static bool Outside(DateTime? value, DateTime start, DateTime end) =>
        value is { } v && (v < start || v > end);

    private static List<PlannedManoeuvre> ResolveManoeuvres(
        LegRow row, Dictionary<string, PlannedManoeuvre> catalogue, List<PlanIssue> issues)
    {
        var resolved = new List<PlannedManoeuvre>();
        var seq = 0;

        foreach (var code in SplitList(row.Manoeuvres))
        {
            if (!catalogue.TryGetValue(code, out var manoeuvre))
            {
                issues.Add(PlanIssue.Error(row.Where,
                    $"la manovra '{code}' non e' definita nel foglio Manovre."));
                continue;
            }

            resolved.Add(manoeuvre with { Seq = ++seq });
        }

        return resolved;
    }

    /// <summary>Il foglio lo dice: «progressivo dentro il tour, senza buchi».</summary>
    private static void CheckLegNumbering(
        Dictionary<string, PlannedTour> tours, List<PlannedLeg> legs, List<PlanIssue> issues)
    {
        foreach (var group in legs.GroupBy(l => l.TourSlug, StringComparer.OrdinalIgnoreCase))
        {
            var numbers = group.Select(l => l.LegNo).OrderBy(n => n).ToList();

            foreach (var duplicate in numbers.GroupBy(n => n).Where(g => g.Count() > 1))
            {
                issues.Add(PlanIssue.Error(group.First().Where,
                    $"il tour '{group.Key}' ha due leg numero {duplicate.Key}."));
            }

            var expected = Enumerable.Range(1, numbers.Count).ToList();
            if (!numbers.Distinct().OrderBy(n => n).SequenceEqual(expected))
            {
                issues.Add(PlanIssue.Warning(group.First().Where,
                    $"il tour '{group.Key}' ha una numerazione con buchi: "
                    + $"{string.Join(", ", numbers.Distinct())}."));
            }
        }

        foreach (var tour in tours.Values.Where(t =>
                     t.Kind != TourKinds.Container
                     && !legs.Any(l => string.Equals(l.TourSlug, t.Slug, StringComparison.OrdinalIgnoreCase))))
        {
            issues.Add(PlanIssue.Warning(tour.Where, $"il tour '{tour.Slug}' non ha nessuna leg."));
        }
    }

    /// <summary>§11bis regola 5: un traguardo in miglia che non si raggiunge mai.</summary>
    private static void CheckDistanceCompletion(
        Dictionary<string, PlannedTour> tours, List<PlannedLeg> legs, List<PlanIssue> issues)
    {
        foreach (var tour in tours.Values.Where(t => t.CompletionMode == "distance"))
        {
            var sue = legs.Where(l => string.Equals(l.TourSlug, tour.Slug, StringComparison.OrdinalIgnoreCase)).ToList();
            var senzaDistanza = sue.Count(l => l.DistanceNm is null);

            if (senzaDistanza > 0)
            {
                issues.Add(PlanIssue.Error(tour.Where,
                    $"'{tour.Slug}' si completa a miglia, ma {senzaDistanza} leg non hanno una distanza "
                    + "calcolabile: manca un aeroporto in catalogo."));
                continue;
            }

            var totale = sue.Sum(l => l.DistanceNm ?? 0);
            if (tour.RequiredNm is { } richieste && totale < richieste)
            {
                issues.Add(PlanIssue.Error(tour.Where,
                    $"'{tour.Slug}' chiede {richieste} NM ma le sue leg ne offrono {totale:0.#}: "
                    + "il traguardo non si raggiunge nemmeno volandole tutte."));
            }
        }
    }

    // ─── Utilità ─────────────────────────────────────────────────────────────

    private bool CheckIcao(string icao, WorkbookLocation where, string column, List<PlanIssue> issues)
    {
        if (icao.Length != 4 || !icao.All(char.IsAsciiLetterUpper))
        {
            issues.Add(PlanIssue.Error(where, $"{column}: '{icao}' non e' un ICAO."));
            return false;
        }

        if (!airports.TryGetPosition(icao, out _))
        {
            issues.Add(PlanIssue.Error(where,
                $"{column}: l'aeroporto '{icao}' non e' in catalogo."));
            return false;
        }

        return true;
    }

    private static string? Clean(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static List<string> SplitList(string? value) =>
        value is null
            ? []
            : [.. value.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)];

    private static bool? ParseBool(string? value) => Clean(value)?.ToLowerInvariant() switch
    {
        "si" or "sì" or "yes" or "true" or "1" or "on" => true,
        "no" or "false" or "0" or "off" => false,
        _ => null,
    };

    private static int? ParseInt(
        string? value, WorkbookLocation where, string column, List<PlanIssue> issues, int? fallback = null)
    {
        if (Clean(value) is not { } text)
        {
            return fallback;
        }

        if (int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed))
        {
            return parsed;
        }

        issues.Add(PlanIssue.Error(where, $"{column}: '{value}' non e' un numero."));
        return fallback;
    }

    private static DateOnly? ParseDate(
        string? value, WorkbookLocation where, string column, List<PlanIssue> issues)
    {
        if (Clean(value) is not { } text)
        {
            issues.Add(PlanIssue.Error(where, $"{column}: manca la data."));
            return null;
        }

        if (DateOnly.TryParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture,
                DateTimeStyles.None, out var parsed))
        {
            return parsed;
        }

        issues.Add(PlanIssue.Error(where, $"{column}: '{value}' non e' una data (attesa aaaa-mm-gg)."));
        return null;
    }

    private static DateTime? ParseDateTime(
        string? value, WorkbookLocation where, string column, List<PlanIssue> issues)
    {
        if (Clean(value) is not { } text)
        {
            return null;
        }

        string[] formats = ["yyyy-MM-dd", "yyyy-MM-dd HH:mm"];

        if (DateTime.TryParseExact(text, formats, CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var parsed))
        {
            return parsed;
        }

        issues.Add(PlanIssue.Error(where, $"{column}: '{value}' non e' una data."));
        return null;
    }

    private static string ParseEnum(
        string? value, string[] allowed, string column,
        WorkbookLocation where, List<PlanIssue> issues, string fallback)
    {
        if (Clean(value) is not { } text)
        {
            return fallback;
        }

        var normalised = text.ToLowerInvariant();
        if (allowed.Contains(normalised, StringComparer.Ordinal))
        {
            return normalised;
        }

        issues.Add(PlanIssue.Error(where,
            $"{column}: '{value}' non e' ammesso. Valori: {string.Join(", ", allowed)}."));
        return fallback;
    }
}
