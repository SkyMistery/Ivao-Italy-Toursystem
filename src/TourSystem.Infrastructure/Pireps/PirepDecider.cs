using Microsoft.EntityFrameworkCore;
using TourSystem.Application.Pireps;
using TourSystem.Domain.Entities.Pireps;
using TourSystem.Infrastructure.Persistence;

namespace TourSystem.Infrastructure.Pireps;

/// <summary>
/// La decisione umana su un PIREP: il gesto per cui esiste tutto il resto.
/// <para>
/// Due cose la governano, e nessuna delle due è un controllo applicativo di
/// cortesia:
/// </para>
/// <list type="number">
///   <item><b>Comanda il token del lease.</b> L'<c>UPDATE</c> finale è vincolato
///   a <c>lock_token</c> e a <c>status = 'in_review'</c>: se il lease è scaduto
///   mentre l'operatore scriveva il commento, e nel frattempo ha deciso un
///   altro, questa decisione <b>non passa</b> invece di sovrascrivere in
///   silenzio (§7.6, punto 4).</item>
///   <item><b>Un rigetto ha sempre un motivo</b> (§7.2): il codice sta nel
///   catalogo, e finisce nel dossier accanto alla riga che lo racconta.</item>
/// </list>
/// <para>
/// Restano fuori, e non per dimenticanza: l'aggiornamento di
/// <c>pilot_tour_progress</c> — che è una proiezione (§6.3) — la mail di
/// feedback, la rivalutazione degli award e l'idempotenza della richiesta
/// (§7.6, punto 5).
/// </para>
/// <para>
/// ⚠️ E una che è meglio dire ad alta voce: <c>pilot_record.expires_on</c>
/// resta <c>null</c>. §7.6.1 dice che i warning decadono a fine stagione, con
/// una regola configurabile (<c>warning_reset</c>) che <b>non esiste ancora</b>
/// nella configurazione di divisione. Finché non c'è, «i warning decadono» è
/// una frase del documento e non un comportamento del sistema: <b>nel dossier
/// contano tutti, per sempre</b>.
/// </para>
/// </summary>
public sealed class PirepDecider(TourSystemDbContext db, TimeProvider clock)
{
    public async Task<DecisionResult> DecideAsync(
        int pirepId,
        int me,
        Guid token,
        Decision decision,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(decision);

        var problems = await ValidateAsync(decision, cancellationToken).ConfigureAwait(false);

        if (problems.Count > 0)
        {
            return new DecisionResult(DecisionStatus.Invalid, problems);
        }

        var now = clock.GetUtcNow().UtcDateTime;
        var stato = decision.Kind == DecisionKind.Accept
            ? PirepStatuses.Accepted
            : PirepStatuses.Rejected;

        var owns = db.Database.CurrentTransaction is null;
        var transaction = owns
            ? await db.Database.BeginTransactionAsync(cancellationToken).ConfigureAwait(false)
            : null;

        try
        {
            // Serve prima dell'UPDATE: dopo, il PIREP non e' piu' in revisione e
            // la riga di dossier non saprebbe piu' a quale tour e leg appartiene.
            var contesto = await db.Pireps
                .Where(p => p.Id == pirepId)
                .Select(p => new { p.DivisionId, p.PilotVid, p.TourId, p.LegId, p.FlownDay })
                .FirstOrDefaultAsync(cancellationToken)
                .ConfigureAwait(false);

            var updated = await db.Pireps
                .Where(p => p.Id == pirepId
                            && p.LockToken == token
                            && p.Status == PirepStatuses.InReview)
                .ExecuteUpdateAsync(
                    s => s
                        .SetProperty(p => p.Status, stato)
                        .SetProperty(p => p.DecidedByVid, me)
                        .SetProperty(p => p.DecidedAt, now)
                        .SetProperty(p => p.DecisionComment, decision.Comment)
                        .SetProperty(p => p.LockToken, (Guid?)null)
                        .SetProperty(p => p.LockExpiresAt, (DateTime?)null),
                    cancellationToken)
                .ConfigureAwait(false);

            if (updated != 1 || contesto is null)
            {
                if (transaction is not null)
                {
                    await transaction.RollbackAsync(cancellationToken).ConfigureAwait(false);
                }

                return new DecisionResult(DecisionStatus.Conflict, []);
            }

            db.PirepTransitions.Add(new PirepTransition
            {
                PirepId = pirepId,
                FromStatus = PirepStatuses.InReview,
                ToStatus = stato,
                ActorVid = me,
                Reason = decision.Comment,
                At = now,
            });

            long? recordId = null;

            if (decision.Severity is { } severita)
            {
                var record = new PilotRecord
                {
                    DivisionId = contesto.DivisionId,
                    PilotVid = contesto.PilotVid,
                    OccurredOn = contesto.FlownDay,
                    TourId = contesto.TourId,
                    LegId = contesto.LegId,
                    PirepId = pirepId,
                    Severity = severita,
                    SuggestedSeverity = decision.SuggestedSeverity,
                    DeviationReason = decision.DeviationReason,
                    Note = decision.Note,
                    CreatedByVid = me,
                    CreatedAt = now,
                };

                db.PilotRecords.Add(record);
                await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

                foreach (var codice in decision.ReasonCodes.Distinct(StringComparer.Ordinal))
                {
                    db.PilotRecordReasons.Add(new PilotRecordReason
                    {
                        RecordId = record.Id,
                        ReasonCode = codice,
                    });
                }

                recordId = record.Id;
            }

            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

            if (transaction is not null)
            {
                await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
            }

            return new DecisionResult(DecisionStatus.Recorded, [], recordId);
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

    private async Task<List<string>> ValidateAsync(
        Decision decision, CancellationToken cancellationToken)
    {
        var problems = new List<string>();

        if (decision.Kind != DecisionKind.Accept && decision.ReasonCodes.Count == 0)
        {
            problems.Add(
                "Un rigetto vuole almeno un motivo: e' quello che il pilota legge, "
                + "ed e' quello che si conta quando si guarda se ha gia' sbagliato.");
        }

        if (decision.Severity is { } severita && !Severita.Contains(severita))
        {
            problems.Add($"Severita' sconosciuta: '{severita}'.");
        }

        // Uno scostamento dal suggerimento e' legittimo, ma si spiega (§7.6.1).
        if (decision.SuggestedSeverity is not null
            && decision.Severity is not null
            && !string.Equals(decision.Severity, decision.SuggestedSeverity, StringComparison.Ordinal)
            && string.IsNullOrWhiteSpace(decision.DeviationReason))
        {
            problems.Add(
                "La decisione si scosta da quello che la soglia suggeriva: serve una riga "
                + "di motivo, perche' a posteriori si possa capire perche' questo caso e' "
                + "stato trattato diversamente dagli altri.");
        }

        if (decision.ReasonCodes.Count > 0)
        {
            // fk_prr_reason li rifiuterebbe comunque: qui si guadagna un
            // messaggio invece di un'eccezione a meta' transazione.
            var codici = decision.ReasonCodes.ToArray();
            var noti = await db.ReasonCodes
                .Where(r => codici.Contains(r.Code))
                .Select(r => r.Code)
                .ToListAsync(cancellationToken)
                .ConfigureAwait(false);

            foreach (var ignoto in decision.ReasonCodes.Except(noti, StringComparer.Ordinal))
            {
                problems.Add($"Motivo fuori catalogo: '{ignoto}'.");
            }
        }

        if (decision.Severity is null && decision.Kind == DecisionKind.Reject)
        {
            problems.Add(
                "Un rigetto lascia sempre una riga nel dossier: va detto con quale gravita'.");
        }

        return problems;
    }

    private static readonly HashSet<string> Severita = new(StringComparer.Ordinal)
    {
        RecordSeverities.Info,
        RecordSeverities.Warning,
        RecordSeverities.FinalWarning,
        RecordSeverities.Rejection,
    };
}
