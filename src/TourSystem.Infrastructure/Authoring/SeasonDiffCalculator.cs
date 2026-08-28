using System.Globalization;
using Microsoft.EntityFrameworkCore;
using TourSystem.Application.Authoring;
using TourSystem.Application.Authorization;
using TourSystem.Domain.Entities.Authoring;
using TourSystem.Infrastructure.Persistence;

namespace TourSystem.Infrastructure.Authoring;

/// <summary>
/// Confronta un piano letto da un file con quello che c'è già nel database, e
/// dice che cosa cambierebbe (ADR-028).
/// <para>
/// Non scrive niente. È la metà dell'importazione che si può guardare senza
/// rischiare, e senza la quale l'altra metà non andrebbe mai lanciata con
/// serenità.
/// </para>
/// </summary>
public sealed class SeasonDiffCalculator(TourSystemDbContext db, DivisionOptions division)
{
    public async Task<SeasonDiff> CompareAsync(SeasonPlan plan, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(plan);

        var divisionId = await db.Divisions
            .Where(d => d.Code == division.Code)
            .Select(d => d.Id)
            .SingleAsync(cancellationToken).ConfigureAwait(false);

        var season = await db.Seasons
            .SingleOrDefaultAsync(s => s.DivisionId == divisionId && s.Year == plan.Year, cancellationToken)
            .ConfigureAwait(false);

        if (season is null)
        {
            // Stagione nuova: tutto si crea, e non c'e' niente da confrontare.
            return new SeasonDiff(
                false,
                [.. plan.Tours.Select(t => new TourChange(
                    ChangeKind.Create, t.Slug, t.Name, null, []))],
                [.. plan.Legs.Select(l => new LegChange(
                    ChangeKind.Create, l.TourSlug, l.LegNo, $"{l.DepIcao}–{l.ArrIcao}", []))]);
        }

        var existingTours = await db.Tours
            .Where(t => t.SeasonId == season.Id)
            .ToDictionaryAsync(t => t.Slug, StringComparer.OrdinalIgnoreCase, cancellationToken)
            .ConfigureAwait(false);

        var tourIds = existingTours.Values.Select(t => t.Id).ToList();

        var existingLegs = await db.Legs
            .Where(l => tourIds.Contains(l.TourId))
            .ToListAsync(cancellationToken).ConfigureAwait(false);

        var slugById = existingTours.Values.ToDictionary(t => t.Id, t => t.Slug);

        return new SeasonDiff(
            true,
            CompareTours(plan, existingTours),
            CompareLegs(plan, existingLegs, slugById));
    }

    private static List<TourChange> CompareTours(
        SeasonPlan plan, Dictionary<string, Tour> existing)
    {
        var changes = new List<TourChange>();

        foreach (var planned in plan.Tours)
        {
            if (!existing.TryGetValue(planned.Slug, out var current))
            {
                changes.Add(new TourChange(ChangeKind.Create, planned.Slug, planned.Name, null, []));
                continue;
            }

            var fields = new List<FieldChange>();
            Compare(fields, "name", current.Name, planned.Name);
            Compare(fields, "starts_on", current.StartsOn, planned.StartsOn);
            Compare(fields, "ends_on", current.EndsOn, planned.EndsOn);
            Compare(fields, "kind", current.Kind, planned.Kind);
            Compare(fields, "leg_order", current.LegOrder, planned.LegOrder);
            Compare(fields, "leg_chaining", current.LegChaining, planned.LegChaining);
            Compare(fields, "completion_mode", current.CompletionMode, planned.CompletionMode);
            Compare(fields, "required_legs", current.RequiredLegs, planned.RequiredLegs);
            Compare(fields, "required_nm", current.RequiredNm, planned.RequiredNm);
            Compare(fields, "required_subtours", current.RequiredSubtours, planned.RequiredSubtours);
            Compare(fields, "generation_mode", current.GenerationMode, planned.GenerationMode);
            Compare(fields, "start_at_hub", current.StartAtHub, planned.StartAtHub);
            Compare(fields, "return_to_hub", current.ReturnToHub, planned.ReturnToHub);
            Compare(fields, "report_deadline_days", current.ReportDeadlineDays, planned.ReportDeadlineDays);
            Compare(fields, "report_deadline_mode", current.ReportDeadlineMode, planned.ReportDeadlineMode);
            Compare(fields, "reject_grace_minutes", current.RejectGraceMinutes, planned.RejectGraceMinutes);
            Compare(fields, "allow_diversion", current.AllowDiversion, planned.AllowDiversion);
            Compare(fields, "diversion_max_gap_hours", current.DiversionMaxGapHours, planned.DiversionMaxGapHours);

            changes.Add(new TourChange(
                fields.Count == 0 ? ChangeKind.Unchanged : ChangeKind.Update,
                planned.Slug, planned.Name, current.Status, fields));
        }

        var pianificati = plan.Tours.Select(t => t.Slug).ToHashSet(StringComparer.OrdinalIgnoreCase);

        foreach (var orfano in existing.Values.Where(t => !pianificati.Contains(t.Slug)))
        {
            changes.Add(new TourChange(
                ChangeKind.Missing, orfano.Slug, orfano.Name, orfano.Status, []));
        }

        return changes;
    }

    private static List<LegChange> CompareLegs(
        SeasonPlan plan, List<Leg> existing, Dictionary<int, string> slugById)
    {
        var changes = new List<LegChange>();

        // Lo slug fa da chiave insieme al numero di leg. Si normalizza da tutte
        // e due le parti: uno slug scritto con una maiuscola diversa nel file e'
        // lo stesso tour, non uno nuovo.
        var current = existing
            .Where(l => slugById.ContainsKey(l.TourId))
            .ToDictionary(l => (slugById[l.TourId].ToUpperInvariant(), l.LegNo));

        foreach (var planned in plan.Legs)
        {
            var route = $"{planned.DepIcao}–{planned.ArrIcao}";

            if (!current.TryGetValue((planned.TourSlug.ToUpperInvariant(), planned.LegNo), out var leg))
            {
                changes.Add(new LegChange(
                    ChangeKind.Create, planned.TourSlug, planned.LegNo, route, []));
                continue;
            }

            var fields = new List<FieldChange>();
            Compare(fields, "title", leg.Title, planned.Title);
            Compare(fields, "dep_icao", leg.DepIcao, planned.DepIcao);
            Compare(fields, "arr_icao", leg.ArrIcao, planned.ArrIcao);
            Compare(fields, "distance_nm", leg.DistanceNm, planned.DistanceNm);
            Compare(fields, "prescribed_route", leg.PrescribedRoute, planned.PrescribedRoute);
            Compare(fields, "window_from", leg.WindowFrom, planned.WindowFrom);
            Compare(fields, "window_to", leg.WindowTo, planned.WindowTo);
            Compare(fields, "points", leg.Points, planned.Points);
            Compare(fields, "notes", leg.Notes, planned.Notes);

            changes.Add(new LegChange(
                fields.Count == 0 ? ChangeKind.Unchanged : ChangeKind.Update,
                planned.TourSlug, planned.LegNo, route, fields));
        }

        var pianificate = plan.Legs
            .Select(l => (l.TourSlug.ToUpperInvariant(), l.LegNo))
            .ToHashSet();

        foreach (var (chiave, leg) in current.Where(kv => !pianificate.Contains(kv.Key)))
        {
            changes.Add(new LegChange(
                ChangeKind.Missing, chiave.Item1, chiave.Item2,
                $"{leg.DepIcao}–{leg.ArrIcao}", []));
        }

        return changes;
    }

    /// <summary>
    /// Aggiunge una differenza solo se c'è. Il confronto passa da una stringa
    /// invariante di proposito: due date scritte in due culture diverse sono lo
    /// stesso istante, e non devono comparire come una modifica.
    /// </summary>
    private static void Compare<T>(List<FieldChange> fields, string name, T? before, T? after)
    {
        var a = Format(before);
        var b = Format(after);

        if (!string.Equals(a, b, StringComparison.Ordinal))
        {
            fields.Add(new FieldChange(name, a, b));
        }
    }

    private static string? Format<T>(T? value) => value switch
    {
        null => null,
        bool b => b ? "si" : "no",
        DateOnly d => d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        DateTime t => t.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture),
        decimal m => m.ToString("0.#", CultureInfo.InvariantCulture),
        IFormattable f => f.ToString(null, CultureInfo.InvariantCulture),
        _ => value.ToString(),
    };
}
