using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using TourSystem.Application.Auditing;
using TourSystem.Application.Authoring;
using TourSystem.Application.Authorization;
using TourSystem.Domain.Entities.Authoring;
using TourSystem.Infrastructure.Persistence;

namespace TourSystem.Infrastructure.Authoring;

/// <summary>
/// Scrive una stagione a partire da un piano, in modo <b>idempotente e
/// riconciliante</b> (ADR-028): la chiave è <c>(tour, numero di leg)</c>,
/// rilanciare lo stesso file non cambia niente, e il rifiuto è sempre in blocco.
/// <para>
/// Le tre regole che governano tutto, in ordine di forza:
/// </para>
/// <list type="number">
///   <item><b>Una leg già volata non si tocca.</b> Se una modifica o una
///   sparizione riguarda una leg con dei PIREP, l'intera importazione si rifiuta
///   — non si applica la parte buona. Lo pretende ADR-028, e la ragione è che
///   correggere sotto i piedi di chi ha già volato è il modo più rapido di
///   perdere la fiducia dei piloti.</item>
///   <item><b>Dopo la pubblicazione si modifica solo con un motivo.</b> Ogni
///   cambiamento a una leg di un tour pubblicato lascia una riga in
///   <c>leg_amendment</c> con il prima, il dopo e il perché (§5.2).</item>
///   <item><b>Quello che manca non si cancella, si ritira.</b> Una leg che il
///   file non contiene più diventa <c>is_active = 0</c>: non è più volabile, ma
///   esiste ancora, e un tour manager la vede e decide. Si cancella davvero solo
///   su un tour in bozza, dove nessuno ha mai potuto volarla.</item>
/// </list>
/// </summary>
public sealed class SeasonImporter(
    TourSystemDbContext db,
    SeasonDiffCalculator diff,
    DivisionOptions division,
    IAuditLog audit,
    ICurrentActorAccessor actor,
    TimeProvider clock)
{
    public async Task<ImportOutcome> ImportAsync(
        SeasonPlan plan,
        ImportMode mode,
        string reason,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentException.ThrowIfNullOrWhiteSpace(reason);

        var changes = await diff.CompareAsync(plan, cancellationToken).ConfigureAwait(false);
        var refusals = await CheckFlownLegsAsync(plan, changes, mode, cancellationToken).ConfigureAwait(false);

        if (refusals.Count > 0)
        {
            return new ImportOutcome(false, changes, refusals, new ImportCounters(0, 0, 0, 0, 0, 0));
        }

        var owns = db.Database.CurrentTransaction is null;
        var transaction = owns
            ? await db.Database.BeginTransactionAsync(cancellationToken).ConfigureAwait(false)
            : null;

        try
        {
            var counters = await ApplyAsync(plan, changes, mode, reason, cancellationToken)
                .ConfigureAwait(false);

            if (transaction is not null)
            {
                await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
            }

            return new ImportOutcome(true, changes, [], counters);
        }
        catch
        {
            if (transaction is not null)
            {
                await transaction.RollbackAsync(cancellationToken).ConfigureAwait(false);
            }

            throw;
        }
        finally
        {
            if (transaction is not null)
            {
                await transaction.DisposeAsync().ConfigureAwait(false);
            }
        }
    }

    /// <summary>
    /// La regola più forte di ADR-028. Guarda <b>tutte</b> le leg toccate prima
    /// di scrivere una riga, e le elenca tutte: chi ha sbagliato file deve
    /// vedere l'elenco, non il primo nome.
    /// </summary>
    private async Task<List<PlanIssue>> CheckFlownLegsAsync(
        SeasonPlan plan, SeasonDiff changes, ImportMode mode, CancellationToken cancellationToken)
    {
        var toccate = changes.Legs
            .Where(l => l.Kind == ChangeKind.Update
                        || (l.Kind == ChangeKind.Missing && mode == ImportMode.Replace))
            .ToList();

        if (toccate.Count == 0)
        {
            return [];
        }

        var season = await FindSeasonAsync(plan, cancellationToken).ConfigureAwait(false);
        if (season is null)
        {
            return [];
        }

        var legIds = await db.Legs
            .Where(l => db.Tours.Any(t => t.Id == l.TourId && t.SeasonId == season.Id))
            .Select(l => new { l.Id, l.LegNo, TourSlug = db.Tours.First(t => t.Id == l.TourId).Slug })
            .ToListAsync(cancellationToken).ConfigureAwait(false);

        var volate = await LoadFlownLegIdsAsync(
            legIds.Select(l => l.Id).ToList(), cancellationToken).ConfigureAwait(false);

        var refusals = new List<PlanIssue>();

        foreach (var change in toccate)
        {
            var leg = legIds.FirstOrDefault(l =>
                string.Equals(l.TourSlug, change.TourSlug, StringComparison.OrdinalIgnoreCase)
                && l.LegNo == change.LegNo);

            if (leg is not null && volate.Contains(leg.Id))
            {
                refusals.Add(PlanIssue.Error(
                    new WorkbookLocation("Leg", 0),
                    $"la leg {change.LegNo} di '{change.TourSlug}' ({change.Route}) e' gia' stata "
                    + "volata: un'importazione non puo' cambiarla. Serve una modifica puntuale, "
                    + "con il suo motivo."));
            }
        }

        return refusals;
    }

    /// <summary>
    /// Quali leg hanno almeno un PIREP che conta. I ritirati non contano: un
    /// report ritirato non è un volo che qualcuno rivendica.
    /// </summary>
    private async Task<HashSet<int>> LoadFlownLegIdsAsync(
        List<int> legIds, CancellationToken cancellationToken)
    {
        var flown = new HashSet<int>();

        if (legIds.Count == 0)
        {
            return flown;
        }

        // La tabella pirep non è ancora mappata: arriva con F2. Finché non c'è,
        // la si interroga direttamente — meglio una query esplicita che una
        // regola di sicurezza rimandata.
        var connection = db.Database.GetDbConnection();
        var owns = connection.State != System.Data.ConnectionState.Open;

        if (owns)
        {
            await db.Database.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        }

        try
        {
            using var command = connection.CreateCommand();
            command.Transaction = db.Database.CurrentTransaction?.GetDbTransaction();
            command.CommandText =
                "SELECT DISTINCT leg_id FROM pirep WHERE status <> 'withdrawn' AND leg_id IN ("
                + string.Join(',', legIds.Select((_, i) => $"@p{i}")) + ")";

            for (var i = 0; i < legIds.Count; i++)
            {
                var parameter = command.CreateParameter();
                parameter.ParameterName = $"@p{i}";
                parameter.Value = legIds[i];
                command.Parameters.Add(parameter);
            }

            await using var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
            while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
            {
                flown.Add(reader.GetInt32(0));
            }
        }
        finally
        {
            if (owns)
            {
                await db.Database.CloseConnectionAsync().ConfigureAwait(false);
            }
        }

        return flown;
    }

    private async Task<Season?> FindSeasonAsync(SeasonPlan plan, CancellationToken cancellationToken)
    {
        var divisionId = await db.Divisions
            .Where(d => d.Code == division.Code)
            .Select(d => d.Id)
            .SingleAsync(cancellationToken).ConfigureAwait(false);

        return await db.Seasons
            .SingleOrDefaultAsync(s => s.DivisionId == divisionId && s.Year == plan.Year, cancellationToken)
            .ConfigureAwait(false);
    }

    private async Task<ImportCounters> ApplyAsync(
        SeasonPlan plan, SeasonDiff changes, ImportMode mode, string reason,
        CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        var actorVid = actor.Current.Vid;

        var divisionId = await db.Divisions
            .Where(d => d.Code == division.Code)
            .Select(d => d.Id)
            .SingleAsync(cancellationToken).ConfigureAwait(false);

        var season = await FindSeasonAsync(plan, cancellationToken).ConfigureAwait(false);

        if (season is null)
        {
            season = new Season
            {
                DivisionId = divisionId,
                Year = plan.Year,
                Name = plan.Name,
                Status = SeasonStatuses.Planning,
                CreatedBy = actorVid,
                CreatedAt = now,
            };
            db.Seasons.Add(season);
            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

            audit.Record("season", AuditActions.Created, season.Id, divisionId,
                after: new { year = season.Year, name = season.Name });
        }

        var toursCreated = 0;
        var toursUpdated = 0;

        var existingTours = await db.Tours
            .Where(t => t.SeasonId == season.Id)
            .ToDictionaryAsync(t => t.Slug, StringComparer.OrdinalIgnoreCase, cancellationToken)
            .ConfigureAwait(false);

        // Prima i contenitori: un subtour ha bisogno che il padre esista già.
        foreach (var planned in plan.Tours.OrderBy(t => t.Kind == TourKinds.Subtour ? 1 : 0))
        {
            if (!existingTours.TryGetValue(planned.Slug, out var tour))
            {
                tour = new Tour
                {
                    DivisionId = divisionId,
                    SeasonId = season.Id,
                    Slug = planned.Slug,
                    Name = planned.Name,
                    Status = TourStatuses.Draft,
                    StartsOn = planned.StartsOn,
                    EndsOn = planned.EndsOn,
                    CreatedBy = actorVid,
                };
                db.Tours.Add(tour);
                existingTours[planned.Slug] = tour;
                toursCreated++;
            }
            else
            {
                toursUpdated++;
            }

            Apply(tour, planned, existingTours);
            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

            await SyncHubsAndFleetAsync(tour, planned, cancellationToken).ConfigureAwait(false);
        }

        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        var (legsCreated, legsUpdated, legsRetired, legsDeleted) = await ApplyLegsAsync(
            plan, changes, mode, reason, existingTours, actorVid, now, cancellationToken)
            .ConfigureAwait(false);

        audit.Record("season", AuditActions.Updated, season.Id, divisionId,
            after: new
            {
                mode = mode.ToString().ToLowerInvariant(),
                reason,
                tours_created = toursCreated,
                tours_updated = toursUpdated,
                legs_created = legsCreated,
                legs_updated = legsUpdated,
                legs_retired = legsRetired,
                legs_deleted = legsDeleted,
            });

        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return new ImportCounters(
            toursCreated, toursUpdated, legsCreated, legsUpdated, legsRetired, legsDeleted);
    }

    private static void Apply(Tour tour, PlannedTour planned, Dictionary<string, Tour> tours)
    {
        tour.Name = planned.Name;
        tour.StartsOn = planned.StartsOn;
        tour.EndsOn = planned.EndsOn;
        tour.Kind = planned.Kind;
        tour.RequiredSubtours = planned.RequiredSubtours;
        tour.LegOrder = planned.LegOrder;
        tour.LegChaining = planned.LegChaining;
        tour.CompletionMode = planned.CompletionMode;
        tour.RequiredLegs = planned.RequiredLegs;
        tour.RequiredNm = planned.RequiredNm;
        tour.GenerationMode = planned.GenerationMode;
        tour.StartAtHub = planned.StartAtHub;
        tour.ReturnToHub = planned.ReturnToHub;
        tour.ReportDeadlineDays = planned.ReportDeadlineDays;
        tour.ReportDeadlineMode = planned.ReportDeadlineMode;
        tour.RejectGraceMinutes = planned.RejectGraceMinutes;
        tour.AllowDiversion = planned.AllowDiversion;
        tour.DiversionMaxGapHours = planned.DiversionMaxGapHours;
        tour.RowVersion++;

        tour.ParentTourId = planned.ParentSlug is not null && tours.TryGetValue(planned.ParentSlug, out var parent)
            ? parent.Id
            : null;
    }

    private async Task SyncHubsAndFleetAsync(
        Tour tour, PlannedTour planned, CancellationToken cancellationToken)
    {
        var hubs = await db.TourHubs.Where(h => h.TourId == tour.Id)
            .ToListAsync(cancellationToken).ConfigureAwait(false);

        db.TourHubs.RemoveRange(hubs.Where(h => !planned.Hubs.Contains(h.Icao, StringComparer.OrdinalIgnoreCase)));

        foreach (var icao in planned.Hubs.Where(i =>
                     !hubs.Any(h => string.Equals(h.Icao, i, StringComparison.OrdinalIgnoreCase))))
        {
            db.TourHubs.Add(new TourHub { TourId = tour.Id, Icao = icao });
        }

        var fleet = await db.TourDefaultFleets.Where(f => f.TourId == tour.Id)
            .ToListAsync(cancellationToken).ConfigureAwait(false);

        db.TourDefaultFleets.RemoveRange(
            fleet.Where(f => !planned.DefaultFleet.Contains(f.IcaoType, StringComparer.OrdinalIgnoreCase)));

        foreach (var type in planned.DefaultFleet.Where(t =>
                     !fleet.Any(f => string.Equals(f.IcaoType, t, StringComparison.OrdinalIgnoreCase))))
        {
            db.TourDefaultFleets.Add(new TourDefaultFleet { TourId = tour.Id, IcaoType = type });
        }
    }

    private async Task<(int Created, int Updated, int Retired, int Deleted)> ApplyLegsAsync(
        SeasonPlan plan,
        SeasonDiff changes,
        ImportMode mode,
        string reason,
        Dictionary<string, Tour> tours,
        int? actorVid,
        DateTime now,
        CancellationToken cancellationToken)
    {
        var tourIds = tours.Values.Select(t => t.Id).ToList();
        var existing = await db.Legs
            .Where(l => tourIds.Contains(l.TourId))
            .ToListAsync(cancellationToken).ConfigureAwait(false);

        var byKey = existing.ToDictionary(l => (l.TourId, l.LegNo));
        var created = 0;
        var updated = 0;

        foreach (var planned in plan.Legs)
        {
            if (!tours.TryGetValue(planned.TourSlug, out var tour))
            {
                continue;
            }

            if (!byKey.TryGetValue((tour.Id, planned.LegNo), out var leg))
            {
                leg = new Leg
                {
                    TourId = tour.Id,
                    LegNo = planned.LegNo,
                    DepIcao = planned.DepIcao,
                    ArrIcao = planned.ArrIcao,
                };
                db.Legs.Add(leg);
                byKey[(tour.Id, planned.LegNo)] = leg;
                created++;
            }
            else
            {
                var before = Snapshot(leg);
                updated++;

                // §5.2: dopo la pubblicazione una leg si modifica solo con un
                // motivo, e il motivo resta scritto.
                if (tour.Status is not TourStatuses.Draft and not TourStatuses.Review)
                {
                    db.LegAmendments.Add(new LegAmendment
                    {
                        LegId = leg.Id,
                        BeforeJson = before,
                        AfterJson = Snapshot(leg, planned),
                        Reason = reason,
                        AppliedBy = actorVid ?? 0,
                        AppliedAt = now,
                    });
                }
            }

            leg.TourKind = tour.Kind;
            leg.Title = planned.Title;
            leg.DepIcao = planned.DepIcao;
            leg.ArrIcao = planned.ArrIcao;
            leg.PrescribedRoute = planned.PrescribedRoute;
            leg.DistanceNm = planned.DistanceNm;
            leg.WindowFrom = planned.WindowFrom;
            leg.WindowTo = planned.WindowTo;
            leg.Points = planned.Points;
            leg.Notes = planned.Notes;

            // Una leg che torna nel file torna volabile: l'idempotenza vale nei
            // due versi, altrimenti un ritiro sarebbe una porta a senso unico.
            leg.IsActive = true;
            leg.RowVersion++;
        }

        var retired = 0;
        var deleted = 0;

        if (mode == ImportMode.Replace)
        {
            foreach (var change in changes.Legs.Where(l => l.Kind == ChangeKind.Missing))
            {
                if (!tours.TryGetValue(change.TourSlug, out var tour)
                    || !byKey.TryGetValue((tour.Id, change.LegNo), out var leg))
                {
                    continue;
                }

                if (tour.Status is TourStatuses.Draft or TourStatuses.Review)
                {
                    // In bozza il file e' la verita': nessuno ha potuto volarla.
                    db.Legs.Remove(leg);
                    deleted++;
                    continue;
                }

                if (!leg.IsActive)
                {
                    continue;
                }

                var before = Snapshot(leg);
                leg.IsActive = false;
                leg.RowVersion++;
                retired++;

                db.LegAmendments.Add(new LegAmendment
                {
                    LegId = leg.Id,
                    BeforeJson = before,
                    AfterJson = Snapshot(leg),
                    Reason = $"{reason} — leg non piu' presente nel file di stagione: ritirata, "
                             + "non cancellata. Un tour manager decide che farne.",
                    AppliedBy = actorVid ?? 0,
                    AppliedAt = now,
                });
            }
        }

        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return (created, updated, retired, deleted);
    }

    private static string Snapshot(Leg leg, PlannedLeg? planned = null) => JsonSerializer.Serialize(new
    {
        title = planned is null ? leg.Title : planned.Title,
        dep = planned is null ? leg.DepIcao : planned.DepIcao,
        arr = planned is null ? leg.ArrIcao : planned.ArrIcao,
        distance_nm = planned is null ? leg.DistanceNm : planned.DistanceNm,
        route = planned is null ? leg.PrescribedRoute : planned.PrescribedRoute,
        points = planned is null ? leg.Points : planned.Points,
        is_active = planned is null ? leg.IsActive : true,
    });
}
