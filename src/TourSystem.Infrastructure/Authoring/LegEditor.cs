using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using TourSystem.Application.Auditing;
using TourSystem.Application.Authoring;
using TourSystem.Domain.Entities.Authoring;
using TourSystem.Infrastructure.Persistence;

namespace TourSystem.Infrastructure.Authoring;

/// <summary>
/// Modifica di una leg alla volta. È la strada che l'importazione indica quando
/// si rifiuta: «serve una modifica puntuale, con il suo motivo».
/// <para>
/// Tre cose la distinguono da un salvataggio qualunque, e sono le tre che §9.7.2
/// voleva mettere alla prova per prime:
/// </para>
/// <list type="bullet">
///   <item><b>Concorrenza ottimistica.</b> Due tour manager sulla stessa leg non
///   si sovrascrivono in silenzio: il secondo salvataggio fallisce e lo dice.</item>
///   <item><b>La distanza si ricalcola, non si scrive.</b> Cambiare gli
///   aeroporti aggiorna le miglia da sé.</item>
///   <item><b>Dopo la pubblicazione serve un motivo</b>, e resta scritto in
///   <c>leg_amendment</c> (§5.2).</item>
/// </list>
/// </summary>
public sealed class LegEditor(
    TourSystemDbContext db,
    IAirportLookup airports,
    IAuditLog audit,
    ICurrentActorAccessor actor,
    TimeProvider clock)
{
    public async Task<LegEditModel?> LoadAsync(int legId, CancellationToken cancellationToken)
    {
        var row = await db.Legs
            .Where(l => l.Id == legId)
            .Select(l => new
            {
                Leg = l,
                Tour = db.Tours.First(t => t.Id == l.TourId),
            })
            .SingleOrDefaultAsync(cancellationToken).ConfigureAwait(false);

        if (row is null)
        {
            return null;
        }

        return new LegEditModel
        {
            Id = row.Leg.Id,
            TourSlug = row.Tour.Slug,
            TourStatus = row.Tour.Status,
            LegNo = row.Leg.LegNo,
            RowVersion = row.Leg.RowVersion,
            Title = row.Leg.Title,
            DepIcao = row.Leg.DepIcao,
            ArrIcao = row.Leg.ArrIcao,
            PrescribedRoute = row.Leg.PrescribedRoute,
            WindowFrom = row.Leg.WindowFrom,
            WindowTo = row.Leg.WindowTo,
            Points = row.Leg.Points,
            Notes = row.Leg.Notes,
            IsActive = row.Leg.IsActive,
            DistanceNm = row.Leg.DistanceNm,
            AlreadyFlown = await IsFlownAsync(legId, cancellationToken).ConfigureAwait(false),
        };
    }

    public async Task<LegSaveResult> SaveAsync(
        LegEditModel model, string? reason, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(model);

        var leg = await db.Legs.SingleOrDefaultAsync(l => l.Id == model.Id, cancellationToken)
            .ConfigureAwait(false);

        if (leg is null)
        {
            return new LegSaveResult(LegSaveStatus.Gone, ["La leg non esiste più."]);
        }

        var tour = await db.Tours.SingleAsync(t => t.Id == leg.TourId, cancellationToken)
            .ConfigureAwait(false);

        var problems = Validate(model, tour, reason);
        if (problems.Count > 0)
        {
            return new LegSaveResult(LegSaveStatus.Invalid, problems);
        }

        var dep = model.DepIcao.ToUpperInvariant();
        var arr = model.ArrIcao.ToUpperInvariant();
        var before = Snapshot(leg);

        leg.Title = Clean(model.Title);
        leg.DepIcao = dep;
        leg.ArrIcao = arr;
        leg.PrescribedRoute = Clean(model.PrescribedRoute);
        leg.WindowFrom = model.WindowFrom;
        leg.WindowTo = model.WindowTo;
        leg.Points = model.Points;
        leg.Notes = Clean(model.Notes);
        leg.IsActive = model.IsActive;

        // La distanza non si scrive mai a mano: se sono cambiati gli aeroporti,
        // si ricalcola. È la stessa regola dell'importazione, e vale anche qui —
        // altrimenti bastava una schermata per aggirarla.
        leg.DistanceNm = airports.TryGetPosition(dep, out var from)
                         && airports.TryGetPosition(arr, out var to)
            ? GreatCircle.DistanceNmRounded(from, to)
            : null;

        // La concorrenza si gioca qui: se il valore letto dal form non è più
        // quello nel database, il salvataggio dev'essere quello che fallisce.
        db.Entry(leg).Property(l => l.RowVersion).OriginalValue = model.RowVersion;
        leg.RowVersion = model.RowVersion + 1;

        var now = clock.GetUtcNow().UtcDateTime;

        if (model.RequiresReason)
        {
            db.LegAmendments.Add(new LegAmendment
            {
                LegId = leg.Id,
                BeforeJson = before,
                AfterJson = Snapshot(leg),
                Reason = reason!.Trim(),
                AppliedBy = actor.Current.Vid ?? 0,
                AppliedAt = now,
            });
        }

        audit.Record("leg", AuditActions.Updated, leg.Id, tour.DivisionId,
            before: before, after: Snapshot(leg));

        try
        {
            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            return LegSaveResult.Saved;
        }
        catch (DbUpdateConcurrencyException)
        {
            // Non si ritenta e non si fonde: chi ha perso deve rileggere e
            // decidere. Fondere due modifiche a una leg significa inventarsi
            // che cosa volevano dire due persone.
            db.ChangeTracker.Clear();
            return new LegSaveResult(LegSaveStatus.Conflict,
                ["Qualcun altro ha modificato questa leg mentre la stavi cambiando. "
                 + "Ricarica e guarda che cos'è cambiato prima di rifare la tua modifica."]);
        }
    }

    private List<string> Validate(LegEditModel model, Tour tour, string? reason)
    {
        var problems = new List<string>();

        var dep = model.DepIcao?.Trim().ToUpperInvariant() ?? string.Empty;
        var arr = model.ArrIcao?.Trim().ToUpperInvariant() ?? string.Empty;

        if (!airports.TryGetPosition(dep, out _))
        {
            problems.Add($"L'aeroporto di partenza '{dep}' non è in catalogo.");
        }

        if (!airports.TryGetPosition(arr, out _))
        {
            problems.Add($"L'aeroporto di arrivo '{arr}' non è in catalogo.");
        }

        if (model.WindowFrom is { } from && model.WindowTo is { } to && to < from)
        {
            problems.Add("La finestra finisce prima di cominciare.");
        }

        var start = tour.StartsOn.ToDateTime(TimeOnly.MinValue);
        var end = tour.EndsOn.ToDateTime(TimeOnly.MaxValue);

        // Ogni estremo dev'essere DENTRO il periodo, non solo dalla parte
        // giusta del proprio confine: una finestra tutta successiva alla fine
        // del tour passava, e non e' volabile da nessuno.
        if (Outside(model.WindowFrom, start, end) || Outside(model.WindowTo, start, end))
        {
            problems.Add(
                $"La finestra esce dal periodo del tour ({tour.StartsOn}…{tour.EndsOn}).");
        }

        // §5.2: dopo la pubblicazione non esistono modifiche mute.
        if (model.RequiresReason && string.IsNullOrWhiteSpace(reason))
        {
            problems.Add(
                "Il tour è pubblicato: ogni modifica vuole un motivo, e resta scritto "
                + "nella storia della leg.");
        }

        return problems;
    }

    private static bool Outside(DateTime? value, DateTime start, DateTime end) =>
        value is { } v && (v < start || v > end);

    private async Task<bool> IsFlownAsync(int legId, CancellationToken cancellationToken)
    {
        // La tabella pirep arriva con F2: fino ad allora si interroga direttamente.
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
                "SELECT EXISTS(SELECT 1 FROM pirep WHERE leg_id = @leg AND status <> 'withdrawn')";

            var parameter = command.CreateParameter();
            parameter.ParameterName = "@leg";
            parameter.Value = legId;
            command.Parameters.Add(parameter);

            var result = await command.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false);
            return Convert.ToInt32(result, System.Globalization.CultureInfo.InvariantCulture) == 1;
        }
        finally
        {
            if (owns)
            {
                await db.Database.CloseConnectionAsync().ConfigureAwait(false);
            }
        }
    }

    private static string? Clean(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static string Snapshot(Leg leg) => JsonSerializer.Serialize(new
    {
        title = leg.Title,
        dep = leg.DepIcao,
        arr = leg.ArrIcao,
        distance_nm = leg.DistanceNm,
        route = leg.PrescribedRoute,
        window_from = leg.WindowFrom,
        window_to = leg.WindowTo,
        points = leg.Points,
        notes = leg.Notes,
        is_active = leg.IsActive,
    });
}
