using Microsoft.EntityFrameworkCore;
using TourSystem.Application.Authorization;
using TourSystem.Application.Pireps;
using TourSystem.Domain.Entities.Pireps;
using TourSystem.Infrastructure.Persistence;

namespace TourSystem.Infrastructure.Pireps;

/// <summary>
/// Chi distribuisce il lavoro di revisione: <b>la coda dei PIREP e il suo
/// lease</b> (§7.6). Tre cose la distinguono da un elenco con un flag «preso»:
/// <list type="number">
///   <item><b>La presa in carico è una sola UPDATE condizionata</b>, non un
///   SELECT seguito da un UPDATE: fra i due ci starebbe una gara.</item>
///   <item><b>Il lease scade.</b> Chi chiude la scheda non blocca niente più a
///   lungo di <see cref="ReviewLease.Duration"/>.</item>
///   <item><b>La coda nasconde i PIREP di chi guarda.</b> Che un validatore non
///   possa decidere il proprio lo impone già il server
///   (<c>ck_pirep_self_assign</c>): qui si evita che lo scopra schiantandosi
///   contro l'errore del vincolo (ADR-033).</item>
/// </list>
/// <para>
/// Gli orari li dà <see cref="TimeProvider"/> e non <c>NOW(3)</c> del server:
/// applicazione e database stanno sulla stessa macchina (il Plesk della
/// divisione), e un lease che si possa far scadere in un test vale più di un
/// millesimo di secondo di precisione.
/// </para>
/// </summary>
public sealed class ReviewDispatcher(
    TourSystemDbContext db,
    DivisionOptions division,
    TimeProvider clock)
{
    /// <summary>
    /// Che cosa c'è da rivedere, per gli occhi di <paramref name="viewerVid"/>.
    /// I suoi PIREP non ci sono. In cima gli <c>unmatched</c>: nessuna sessione
    /// del tracker li sostiene, quindi sono quelli che costano più tempo se
    /// aspettano (§7.2).
    /// </summary>
    public async Task<IReadOnlyList<QueueEntry>> ListAsync(
        int viewerVid, CancellationToken cancellationToken)
    {
        var divisionId = await DivisionIdAsync(cancellationToken).ConfigureAwait(false);

        return await db.Pireps
            .Where(p => p.DivisionId == divisionId
                        && p.PilotVid != viewerVid
                        && (p.Status == PirepStatuses.ReadyForReview
                            || p.Status == PirepStatuses.InReview))
            .OrderByDescending(p => p.IsUnmatched)
            .ThenBy(p => p.SubmittedAt)
            .Select(p => new QueueEntry(
                p.Id,
                p.PilotVid,
                p.Status,
                p.SubmittedAt,
                p.IsUnmatched,
                p.IsDiverted,
                p.TourId,
                db.Tours.Where(t => t.Id == p.TourId).Select(t => t.Name).FirstOrDefault(),
                db.Legs.Where(l => l.Id == p.LegId).Select(l => (int?)l.LegNo).FirstOrDefault(),
                p.AssignedToVid,
                p.AssignedAt,
                p.LockExpiresAt))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
    }

    /// <summary>
    /// Prende in carico. L'<c>UPDATE</c> vale solo se il PIREP è ancora da
    /// rivedere e se nessun altro lo tiene con un lease vivo; se non tocca
    /// niente si guarda <i>perché</i>, per poterlo dire.
    /// </summary>
    public async Task<TakeResult> TakeAsync(
        int pirepId, int me, CancellationToken cancellationToken)
    {
        var divisionId = await DivisionIdAsync(cancellationToken).ConfigureAwait(false);
        var now = clock.GetUtcNow().UtcDateTime;
        var token = Guid.NewGuid();
        var expires = now + ReviewLease.Duration;

        var preso = await InsiemeAsync(
            async () =>
            {
                var updated = await db.Pireps
                    .Where(p => p.Id == pirepId
                                && p.DivisionId == divisionId
                                && p.PilotVid != me
                                && (p.Status == PirepStatuses.ReadyForReview
                                    || p.Status == PirepStatuses.InReview)
                                && (p.AssignedToVid == null
                                    || p.AssignedToVid == me
                                    || p.LockExpiresAt < now))
                    .ExecuteUpdateAsync(
                        s => s
                            .SetProperty(p => p.AssignedToVid, me)
                            .SetProperty(p => p.AssignedAt, now)
                            .SetProperty(p => p.LockExpiresAt, expires)
                            .SetProperty(p => p.LockToken, token)
                            .SetProperty(p => p.Status, PirepStatuses.InReview),
                        cancellationToken)
                    .ConfigureAwait(false);

                if (updated != 1)
                {
                    return false;
                }

                db.PirepTransitions.Add(new PirepTransition
                {
                    PirepId = pirepId,
                    FromStatus = PirepStatuses.ReadyForReview,
                    ToStatus = PirepStatuses.InReview,
                    ActorVid = me,
                    At = now,
                });
                await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

                return true;
            },
            cancellationToken).ConfigureAwait(false);

        return preso
            ? new TakeResult(TakeOutcome.Taken, token)
            : await ExplainAsync(pirepId, divisionId, me, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Sposta in avanti la scadenza. Vale solo per chi tiene il lease <b>con
    /// quel token</b> e solo finché è vivo: un cockpit rimasto aperto oltre la
    /// scadenza non si riprende il PIREP di soppiatto.
    /// </summary>
    public async Task<bool> RenewAsync(
        int pirepId, int me, Guid token, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        var expires = now + ReviewLease.Duration;

        var updated = await db.Pireps
            .Where(p => p.Id == pirepId
                        && p.AssignedToVid == me
                        && p.LockToken == token
                        && p.LockExpiresAt >= now
                        && p.Status == PirepStatuses.InReview)
            .ExecuteUpdateAsync(
                s => s.SetProperty(p => p.LockExpiresAt, expires),
                cancellationToken)
            .ConfigureAwait(false);

        return updated == 1;
    }

    /// <summary>
    /// Rilascia senza decidere: il PIREP torna in coda subito, invece di
    /// aspettare la scadenza (§7.6, punto 3).
    /// </summary>
    public async Task<bool> ReleaseAsync(
        int pirepId, int me, Guid token, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow().UtcDateTime;

        return await InsiemeAsync(
            async () =>
            {
                var updated = await db.Pireps
                    .Where(p => p.Id == pirepId
                                && p.AssignedToVid == me
                                && p.LockToken == token
                                && p.Status == PirepStatuses.InReview)
                    .ExecuteUpdateAsync(
                        s => s
                            .SetProperty(p => p.AssignedToVid, (int?)null)
                            .SetProperty(p => p.AssignedAt, (DateTime?)null)
                            .SetProperty(p => p.LockExpiresAt, (DateTime?)null)
                            .SetProperty(p => p.LockToken, (Guid?)null)
                            .SetProperty(p => p.Status, PirepStatuses.ReadyForReview),
                        cancellationToken)
                    .ConfigureAwait(false);

                if (updated != 1)
                {
                    return false;
                }

                db.PirepTransitions.Add(new PirepTransition
                {
                    PirepId = pirepId,
                    FromStatus = PirepStatuses.InReview,
                    ToStatus = PirepStatuses.ReadyForReview,
                    ActorVid = me,
                    Reason = "rilasciato senza decidere",
                    At = now,
                });
                await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

                return true;
            },
            cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Il cambio di lease e il passaggio di stato che lo racconta sono
    /// <b>una cosa sola</b>: una storia decisionale che si possa salvare per
    /// conto suo, prima o poi racconta un passaggio mai avvenuto — o ne perde uno.
    /// </summary>
    private async Task<bool> InsiemeAsync(
        Func<Task<bool>> lavoro, CancellationToken cancellationToken)
    {
        var owns = db.Database.CurrentTransaction is null;
        var transaction = owns
            ? await db.Database.BeginTransactionAsync(cancellationToken).ConfigureAwait(false)
            : null;

        try
        {
            var esito = await lavoro().ConfigureAwait(false);

            if (transaction is not null)
            {
                await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
            }

            return esito;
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

    private async Task<TakeResult> ExplainAsync(
        int pirepId, int divisionId, int me, CancellationToken cancellationToken)
    {
        var row = await db.Pireps
            .Where(p => p.Id == pirepId && p.DivisionId == divisionId)
            .Select(p => new
            {
                p.PilotVid,
                p.Status,
                p.AssignedToVid,
                p.AssignedAt,
            })
            .FirstOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);

        if (row is null)
        {
            return new TakeResult(TakeOutcome.NotFound);
        }

        if (row.PilotVid == me)
        {
            return new TakeResult(TakeOutcome.Own);
        }

        if (row.Status is not (PirepStatuses.ReadyForReview or PirepStatuses.InReview))
        {
            return new TakeResult(TakeOutcome.NotInQueue);
        }

        return new TakeResult(
            TakeOutcome.HeldByOther,
            HeldByVid: row.AssignedToVid,
            HeldSince: row.AssignedAt);
    }

    private Task<int> DivisionIdAsync(CancellationToken cancellationToken) =>
        db.Divisions
            .Where(d => d.Code == division.Code)
            .Select(d => d.Id)
            .SingleAsync(cancellationToken);
}
