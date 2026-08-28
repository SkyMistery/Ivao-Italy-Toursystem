using Microsoft.EntityFrameworkCore;
using TourSystem.Application.Auditing;
using TourSystem.Application.Authorization;
using TourSystem.Domain.Entities.Authoring;
using TourSystem.Infrastructure.Persistence;

namespace TourSystem.Infrastructure.Authoring;

/// <summary>Che cosa è stato clonato, e che cosa no.</summary>
public sealed record CloneResult(
    short SourceYear,
    short TargetYear,
    int ToursCloned,
    int ToursSkipped,
    int LegsCloned,
    int RetiredLegsLeftBehind,
    IReadOnlyList<string> Notes);

/// <summary>
/// Clona una stagione nella successiva. È la ragione per cui F1 esiste: «la
/// stagione successiva si prepara qui».
/// <para>
/// Quattro scelte, e tutte e quattro riguardano <b>cosa non copiare</b>:
/// </para>
/// <list type="bullet">
///   <item><b>Il ruleset si punta, non si copia</b> (§7.1.1). I tour cambiano
///   ogni anno, le regole no: duplicarle significherebbe correggere una
///   tolleranza in dodici posti, e vedere in ogni confronto fra stagioni il
///   rumore di dodici copie identiche invece di ciò che è cambiato per scelta.</item>
///   <item><b>Le leg ritirate restano indietro.</b> Qualcuno le ha tolte per un
///   motivo; farle riapparire nella stagione nuova sarebbe annullare quella
///   decisione senza dirlo a nessuno.</item>
///   <item><b>Lo stato riparte da bozza.</b> Una stagione clonata è materiale da
///   lavorare, non da pubblicare: <c>publish_at</c>, revisori e date di
///   pubblicazione non si portano dietro.</item>
///   <item><b>I tour che esistono già non si toccano.</b> Clonare due volte non
///   raddoppia niente: quello che c'è resta com'è, e si dice che è stato
///   saltato.</item>
/// </list>
/// </summary>
public sealed class SeasonCloner(
    TourSystemDbContext db,
    DivisionOptions division,
    IAuditLog audit,
    ICurrentActorAccessor actor,
    TimeProvider clock)
{
    public async Task<CloneResult> CloneAsync(
        short sourceYear, short targetYear, CancellationToken cancellationToken)
    {
        if (targetYear == sourceYear)
        {
            throw new ArgumentException(
                "Una stagione non si clona su sé stessa.", nameof(targetYear));
        }

        var divisionId = await db.Divisions
            .Where(d => d.Code == division.Code)
            .Select(d => d.Id)
            .SingleAsync(cancellationToken).ConfigureAwait(false);

        var source = await db.Seasons
            .SingleOrDefaultAsync(s => s.DivisionId == divisionId && s.Year == sourceYear, cancellationToken)
            .ConfigureAwait(false)
            ?? throw new InvalidOperationException($"La stagione {sourceYear} non esiste.");

        var now = clock.GetUtcNow().UtcDateTime;
        var shift = targetYear - sourceYear;
        var notes = new List<string>();

        var owns = db.Database.CurrentTransaction is null;
        var transaction = owns
            ? await db.Database.BeginTransactionAsync(cancellationToken).ConfigureAwait(false)
            : null;

        try
        {
            var target = await db.Seasons
                .SingleOrDefaultAsync(s => s.DivisionId == divisionId && s.Year == targetYear, cancellationToken)
                .ConfigureAwait(false);

            if (target is null)
            {
                target = new Season
                {
                    DivisionId = divisionId,
                    Year = targetYear,
                    Name = targetYear.ToString(System.Globalization.CultureInfo.InvariantCulture),
                    Status = SeasonStatuses.Planning,
                    CreatedBy = actor.Current.Vid,
                    CreatedAt = now,
                };
                db.Seasons.Add(target);
                await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            }

            var result = await CloneToursAsync(
                source, target, divisionId, shift, now, notes, cancellationToken).ConfigureAwait(false);

            audit.Record("season", AuditActions.Created, target.Id, divisionId,
                after: new
                {
                    cloned_from = sourceYear,
                    year = targetYear,
                    tours = result.ToursCloned,
                    legs = result.LegsCloned,
                });

            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

            if (transaction is not null)
            {
                await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
            }

            return result;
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

    private async Task<CloneResult> CloneToursAsync(
        Season source, Season target, int divisionId, int shift, DateTime now,
        List<string> notes, CancellationToken cancellationToken)
    {
        var sourceTours = await db.Tours
            .Where(t => t.SeasonId == source.Id)
            .OrderBy(t => t.Kind == TourKinds.Subtour ? 1 : 0)   // i padri per primi
            .ToListAsync(cancellationToken).ConfigureAwait(false);

        var existing = await db.Tours
            .Where(t => t.SeasonId == target.Id)
            .Select(t => t.Slug)
            .ToListAsync(cancellationToken).ConfigureAwait(false);

        var already = new HashSet<string>(existing, StringComparer.OrdinalIgnoreCase);
        var map = new Dictionary<int, Tour>();
        var cloned = 0;
        var skipped = 0;
        var legs = 0;
        var retiredLeftBehind = 0;

        foreach (var old in sourceTours)
        {
            if (already.Contains(old.Slug))
            {
                skipped++;
                notes.Add($"'{old.Slug}' c'era già nella stagione {target.Year}: lasciato com'è.");
                continue;
            }

            var copy = new Tour
            {
                DivisionId = divisionId,
                SeasonId = target.Id,
                CategoryId = old.CategoryId,
                Slug = old.Slug,
                Name = old.Name,

                // Materiale da lavorare, non da pubblicare.
                Status = TourStatuses.Draft,

                Kind = old.Kind,
                RequiredSubtours = old.RequiredSubtours,
                LegOrder = old.LegOrder,
                LegChaining = old.LegChaining,
                CompletionMode = old.CompletionMode,
                RequiredLegs = old.RequiredLegs,
                RequiredNm = old.RequiredNm,
                GenerationMode = old.GenerationMode,
                RotationOrder = old.RotationOrder,
                RotationAtomicity = old.RotationAtomicity,
                WithinRotationOrder = old.WithinRotationOrder,
                StartAtHub = old.StartAtHub,
                ReturnToHub = old.ReturnToHub,
                MaxRotationSpanHours = old.MaxRotationSpanHours,
                DailyLimitsJson = old.DailyLimitsJson,
                RejectGraceMinutes = old.RejectGraceMinutes,
                AllowDiversion = old.AllowDiversion,
                DiversionMaxGapHours = old.DiversionMaxGapHours,
                ReportDeadlineDays = old.ReportDeadlineDays,
                ReportDeadlineMode = old.ReportDeadlineMode,
                RetentionMonths = old.RetentionMonths,

                StartsOn = old.StartsOn.AddYears(shift),
                EndsOn = old.EndsOn.AddYears(shift),

                // §7.1.1: si punta allo stesso ruleset, non se ne copia uno.
                RulesetId = old.RulesetId,

                // E si segue la versione corrente: un tour nuovo non nasce
                // congelato su una versione vecchia di regolamento.
                PinnedRulesetVersionId = null,

                ClonedFromTourId = old.Id,
                CreatedBy = actor.Current.Vid,
            };

            db.Tours.Add(copy);
            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

            map[old.Id] = copy;
            cloned++;

            if (old.ParentTourId is { } parentId && map.TryGetValue(parentId, out var parent))
            {
                copy.ParentTourId = parent.Id;
            }
            else if (old.ParentTourId is not null)
            {
                notes.Add($"'{old.Slug}' aveva un padre che non è stato clonato: resta senza.");
                copy.Kind = TourKinds.Standalone;
            }

            if (old.EndSeasonId is not null)
            {
                notes.Add(
                    $"'{old.Slug}' attraversava due stagioni: la copia no, va ridichiarato a mano.");
            }

            await CloneTourChildrenAsync(old, copy, cancellationToken).ConfigureAwait(false);

            var (clonate, ritirate) = await CloneLegsAsync(
                old, copy, shift, cancellationToken).ConfigureAwait(false);

            legs += clonate;
            retiredLeftBehind += ritirate;

            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }

        return new CloneResult(
            source.Year, target.Year, cloned, skipped, legs, retiredLeftBehind, notes);
    }

    private async Task CloneTourChildrenAsync(Tour old, Tour copy, CancellationToken cancellationToken)
    {
        foreach (var hub in await db.TourHubs.Where(h => h.TourId == old.Id)
                     .ToListAsync(cancellationToken).ConfigureAwait(false))
        {
            db.TourHubs.Add(new TourHub { TourId = copy.Id, Icao = hub.Icao });
        }

        foreach (var type in await db.TourDefaultFleets.Where(f => f.TourId == old.Id)
                     .ToListAsync(cancellationToken).ConfigureAwait(false))
        {
            db.TourDefaultFleets.Add(new TourDefaultFleet { TourId = copy.Id, IcaoType = type.IcaoType });
        }

        foreach (var rule in await db.TourCallsignRules.Where(r => r.TourId == old.Id)
                     .ToListAsync(cancellationToken).ConfigureAwait(false))
        {
            db.TourCallsignRules.Add(new TourCallsignRule
            {
                TourId = copy.Id, Pattern = rule.Pattern, Mode = rule.Mode,
            });
        }

        // I testi seguono il tour: senza, la stagione nuova nascerebbe muta, e
        // per pubblicare servirebbe riscrivere tutto da capo in due lingue.
        foreach (var text in await db.TourTranslations.Where(t => t.TourId == old.Id)
                     .ToListAsync(cancellationToken).ConfigureAwait(false))
        {
            db.TourTranslations.Add(new TourTranslation
            {
                TourId = copy.Id,
                Lang = text.Lang,
                Subtitle = text.Subtitle,
                DescriptionHtml = text.DescriptionHtml,
                RulesHtml = text.RulesHtml,
                Version = 1,
                UpdatedAt = clock.GetUtcNow().UtcDateTime,
            });
        }
    }

    private async Task<(int Cloned, int RetiredLeftBehind)> CloneLegsAsync(
        Tour old, Tour copy, int shift, CancellationToken cancellationToken)
    {
        var rotations = new Dictionary<int, Rotation>();

        foreach (var rotation in await db.Rotations.Where(r => r.TourId == old.Id)
                     .ToListAsync(cancellationToken).ConfigureAwait(false))
        {
            var nuova = new Rotation
            {
                TourId = copy.Id,
                Seq = rotation.Seq,
                Name = rotation.Name,
                DescriptionI18nJson = rotation.DescriptionI18nJson,
            };
            db.Rotations.Add(nuova);
            rotations[rotation.Id] = nuova;
        }

        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        var sourceLegs = await db.Legs
            .Where(l => l.TourId == old.Id)
            .OrderBy(l => l.LegNo)
            .ToListAsync(cancellationToken).ConfigureAwait(false);

        var cloned = 0;
        var retired = sourceLegs.Count(l => !l.IsActive);

        foreach (var leg in sourceLegs.Where(l => l.IsActive))
        {
            var copia = new Leg
            {
                TourId = copy.Id,
                TourKind = copy.Kind,
                RotationId = leg.RotationId is { } id && rotations.TryGetValue(id, out var r)
                    ? r.Id
                    : null,
                LegNo = leg.LegNo,
                SeqInRotation = leg.SeqInRotation,
                Title = leg.Title,
                DepIcao = leg.DepIcao,
                ArrIcao = leg.ArrIcao,
                PrescribedRoute = leg.PrescribedRoute,

                // Gli aeroporti non cambiano, quindi la distanza nemmeno: non
                // c'è motivo di ricalcolarla, e copiarla la tiene coerente con
                // quella su cui il tour vecchio era stato pubblicato.
                DistanceNm = leg.DistanceNm,

                WindowFrom = leg.WindowFrom?.AddYears(shift),
                WindowTo = leg.WindowTo?.AddYears(shift),
                RulesetId = leg.RulesetId,
                Points = leg.Points,
                Notes = leg.Notes,
                IsActive = true,
            };

            db.Legs.Add(copia);
            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

            await CloneLegChildrenAsync(leg, copia, cancellationToken).ConfigureAwait(false);
            cloned++;
        }

        return (cloned, retired);
    }

    private async Task CloneLegChildrenAsync(Leg old, Leg copy, CancellationToken cancellationToken)
    {
        foreach (var a in await db.LegAircraft.Where(x => x.LegId == old.Id)
                     .ToListAsync(cancellationToken).ConfigureAwait(false))
        {
            db.LegAircraft.Add(new LegAircraft
            {
                LegId = copy.Id, Kind = a.Kind, Value = a.Value, Mode = a.Mode,
            });
        }

        foreach (var c in await db.LegCallsignRules.Where(x => x.LegId == old.Id)
                     .ToListAsync(cancellationToken).ConfigureAwait(false))
        {
            db.LegCallsignRules.Add(new LegCallsignRule
            {
                LegId = copy.Id, Pattern = c.Pattern, Mode = c.Mode,
            });
        }

        foreach (var r in await db.LegRules.Where(x => x.LegId == old.Id)
                     .ToListAsync(cancellationToken).ConfigureAwait(false))
        {
            db.LegRules.Add(new LegRule
            {
                LegId = copy.Id,
                Template = r.Template,
                ParamsJson = r.ParamsJson,
                Severity = r.Severity,
                OnDiversion = r.OnDiversion,
                ReasonCode = r.ReasonCode,
                TextI18nJson = r.TextI18nJson,
            });
        }

        foreach (var m in await db.LegManoeuvres.Where(x => x.LegId == old.Id)
                     .ToListAsync(cancellationToken).ConfigureAwait(false))
        {
            db.LegManoeuvres.Add(new LegManoeuvre
            {
                LegId = copy.Id,
                Seq = m.Seq,
                Type = m.Type,
                AirportIcao = m.AirportIcao,
                Runway = m.Runway,
                ApproachKind = m.ApproachKind,
                Count = m.Count,
                Severity = m.Severity,
            });
        }
    }
}
