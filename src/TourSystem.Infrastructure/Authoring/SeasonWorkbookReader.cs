using System.Globalization;
using ClosedXML.Excel;
using TourSystem.Application.Authoring;

namespace TourSystem.Infrastructure.Authoring;

/// <summary>
/// Legge un file di stagione (ADR-026). Fa una cosa sola: portare fuori quello
/// che c'è scritto, con l'indirizzo di ogni cella. Non giudica, non converte,
/// non tocca il database.
/// <para>
/// Due scelte lo rendono robusto a come la gente usa davvero i fogli di calcolo:
/// le colonne si trovano <b>per nome</b> e non per posizione — chi sposta una
/// colonna non rompe niente — e la riga dell'intestazione si cerca invece di
/// darla per scontata, perché prima o poi qualcuno inserirà una riga in cima.
/// </para>
/// </summary>
public static class SeasonWorkbookReader
{
    /// <summary>
    /// Una riga il cui primo campo comincia con <c>#</c> è un esempio o un
    /// commento, e si salta. È la convenzione con cui il modello marca la
    /// riga di esempio.
    /// </summary>
    private const char CommentMarker = '#';

    /// <summary>Entro quante righe dall'alto cercare l'intestazione.</summary>
    private const int HeaderSearchDepth = 12;

    public static SeasonWorkbook Read(Stream stream)
    {
        ArgumentNullException.ThrowIfNull(stream);

        var issues = new List<WorkbookIssue>();
        using var workbook = new XLWorkbook(stream);

        var season = ReadSeason(workbook, issues);
        var tours = ReadSheet(workbook, "Tour", TourHeaders, issues, ReadTour);
        var legs = ReadSheet(workbook, "Leg", LegHeaders, issues, ReadLeg);
        var rotations = ReadSheet(workbook, "Rotazioni", RotationHeaders, issues, ReadRotation);
        var manoeuvres = ReadSheet(workbook, "Manovre", ManoeuvreHeaders, issues, ReadManoeuvre);
        var rules = ReadSheet(workbook, "Regole", RuleHeaders, issues, ReadRule);

        return new SeasonWorkbook(season, tours, legs, rotations, manoeuvres, rules, issues);
    }

    // ─── I fogli ─────────────────────────────────────────────────────────────

    private static readonly string[] TourHeaders =
    [
        "tour_slug", "parent_tour_slug", "required_subtours", "name", "category",
        "starts_on", "ends_on", "generation_mode", "leg_order", "leg_chaining", "hubs",
        "start_at_hub", "return_to_hub", "completion_mode", "required_legs", "required_nm",
        "rotation_order", "rotation_atomicity", "within_rotation_order", "max_rotation_span_hours",
        "daily_limit_tour", "report_deadline_days", "report_deadline_mode", "reject_grace_minutes",
        "allow_diversion", "diversion_max_gap_hours", "flight_rules", "callsign_pattern",
        "default_aircraft", "allowed_wtc", "max_altitude_ft", "required_alternate",
        "points_per_leg", "award_name", "description", "notes",
    ];

    private static readonly string[] LegHeaders =
    [
        "tour_slug", "leg_no", "rotation_code", "seq_in_rotation", "title",
        "dep_icao", "arr_icao", "prescribed_route", "window_from", "window_to",
        "points", "aircraft", "manoeuvres", "notes",
    ];

    private static readonly string[] RotationHeaders =
        ["tour_slug", "rotation_code", "name", "hub_icao", "same_day", "min_legs", "notes"];

    private static readonly string[] ManoeuvreHeaders =
        ["code", "type", "name", "airport_icao", "runway", "approach_kind", "count", "severity"];

    private static readonly string[] RuleHeaders =
        ["scope", "tour_slug", "check_code", "enabled", "on_fail", "parameter", "value", "notes"];

    private static TourRow ReadTour(RowReader r) => new(
        r.Where, r["tour_slug"], r["parent_tour_slug"], r["required_subtours"], r["name"],
        r["category"], r["starts_on"], r["ends_on"], r["generation_mode"], r["leg_order"],
        r["leg_chaining"], r["hubs"], r["start_at_hub"], r["return_to_hub"], r["completion_mode"],
        r["required_legs"], r["required_nm"], r["rotation_order"], r["rotation_atomicity"],
        r["within_rotation_order"], r["max_rotation_span_hours"], r["daily_limit_tour"],
        r["report_deadline_days"], r["report_deadline_mode"], r["reject_grace_minutes"],
        r["allow_diversion"], r["diversion_max_gap_hours"], r["flight_rules"], r["callsign_pattern"],
        r["default_aircraft"], r["allowed_wtc"], r["max_altitude_ft"], r["required_alternate"],
        r["points_per_leg"], r["award_name"], r["description"], r["notes"]);

    private static LegRow ReadLeg(RowReader r) => new(
        r.Where, r["tour_slug"], r["leg_no"], r["rotation_code"], r["seq_in_rotation"],
        r["title"], r["dep_icao"], r["arr_icao"], r["prescribed_route"], r["window_from"],
        r["window_to"], r["points"], r["aircraft"], r["manoeuvres"], r["notes"]);

    private static RotationRow ReadRotation(RowReader r) => new(
        r.Where, r["tour_slug"], r["rotation_code"], r["name"], r["hub_icao"],
        r["same_day"], r["min_legs"], r["notes"]);

    private static ManoeuvreRow ReadManoeuvre(RowReader r) => new(
        r.Where, r["code"], r["type"], r["name"], r["airport_icao"], r["runway"],
        r["approach_kind"], r["count"], r["severity"]);

    private static RuleRow ReadRule(RowReader r) => new(
        r.Where, r["scope"], r["tour_slug"], r["check_code"], r["enabled"],
        r["on_fail"], r["parameter"], r["value"], r["notes"]);

    // ─── Meccanica ───────────────────────────────────────────────────────────

    private static SeasonSheet? ReadSeason(XLWorkbook workbook, List<WorkbookIssue> issues)
    {
        if (!workbook.TryGetWorksheet("Stagione", out var sheet))
        {
            issues.Add(new WorkbookIssue(
                new WorkbookLocation("Stagione", 0), "il foglio 'Stagione' non c'è."));
            return null;
        }

        // Non è una tabella: sono coppie nome/valore in colonna A e B.
        var values = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
        foreach (var row in sheet.RowsUsed())
        {
            var key = Text(row.Cell(1));
            if (!string.IsNullOrEmpty(key))
            {
                values[key] = Text(row.Cell(2));
            }
        }

        return new SeasonSheet(
            values.GetValueOrDefault("division_code"),
            values.GetValueOrDefault("year"),
            values.GetValueOrDefault("name"));
    }

    private static List<T> ReadSheet<T>(
        XLWorkbook workbook,
        string name,
        string[] expected,
        List<WorkbookIssue> issues,
        Func<RowReader, T> map)
    {
        var rows = new List<T>();

        if (!workbook.TryGetWorksheet(name, out var sheet))
        {
            // I fogli facoltativi mancano spesso, e non è un errore: chi non ha
            // rotazioni non deve inventarsi un foglio vuoto.
            if (name is "Tour" or "Leg")
            {
                issues.Add(new WorkbookIssue(
                    new WorkbookLocation(name, 0), $"il foglio '{name}' non c'è."));
            }

            return rows;
        }

        var header = FindHeader(sheet, expected[0]);
        if (header is null)
        {
            issues.Add(new WorkbookIssue(
                new WorkbookLocation(name, 0),
                $"non trovo l'intestazione: nelle prime {HeaderSearchDepth} righe manca "
                + $"una cella '{expected[0]}'."));
            return rows;
        }

        var (headerRow, columns) = header.Value;

        foreach (var missing in expected.Where(h => !columns.ContainsKey(h)))
        {
            issues.Add(new WorkbookIssue(
                new WorkbookLocation(name, headerRow),
                $"manca la colonna '{missing}'."));
        }

        if (issues.Any(i => i.Where.Sheet == name && i.Where.Row == headerRow))
        {
            return rows;
        }

        foreach (var row in sheet.RowsUsed().Where(r => r.RowNumber() > headerRow))
        {
            var first = Text(row.Cell(columns[expected[0]]));

            // Una riga vuota nel mezzo non è un errore: i fogli precompilati ne
            // hanno quaranta in fondo, e nessuno le cancella.
            if (IsEmpty(row, columns))
            {
                continue;
            }

            if (first is not null && first.StartsWith(CommentMarker))
            {
                continue;
            }

            rows.Add(map(new RowReader(
                new WorkbookLocation(name, row.RowNumber()), row, columns)));
        }

        return rows;
    }

    private static (int Row, Dictionary<string, int> Columns)? FindHeader(
        IXLWorksheet sheet, string firstHeader)
    {
        foreach (var row in sheet.RowsUsed().Take(HeaderSearchDepth))
        {
            var columns = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

            foreach (var cell in row.CellsUsed())
            {
                var text = Text(cell);
                if (!string.IsNullOrEmpty(text))
                {
                    columns.TryAdd(text, cell.Address.ColumnNumber);
                }
            }

            if (columns.ContainsKey(firstHeader))
            {
                return (row.RowNumber(), columns);
            }
        }

        return null;
    }

    private static bool IsEmpty(IXLRow row, Dictionary<string, int> columns) =>
        columns.Values.All(c => string.IsNullOrEmpty(Text(row.Cell(c))));

    /// <summary>
    /// Il testo di una cella. Le date si scrivono in ISO invece che nel formato
    /// locale di chi ha compilato: un <c>01/02/2027</c> letto in due paesi
    /// diversi sono due date diverse, e questa è la classe che deve impedirlo.
    /// </summary>
    private static string? Text(IXLCell cell)
    {
        if (cell.IsEmpty())
        {
            return null;
        }

        if (cell.DataType == XLDataType.DateTime && cell.TryGetValue<DateTime>(out var date))
        {
            return date.TimeOfDay == TimeSpan.Zero
                ? date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
                : date.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
        }

        var text = cell.GetString().Trim();
        return text.Length == 0 ? null : text;
    }

    /// <summary>Accesso per nome di colonna a una riga, con l'indirizzo al seguito.</summary>
    private sealed class RowReader(
        WorkbookLocation where, IXLRow row, Dictionary<string, int> columns)
    {
        public WorkbookLocation Where { get; } = where;

        public string? this[string column] =>
            columns.TryGetValue(column, out var index) ? Text(row.Cell(index)) : null;
    }
}
