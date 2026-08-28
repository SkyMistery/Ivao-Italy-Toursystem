using Microsoft.EntityFrameworkCore;
using TourSystem.Application.Auditing;
using TourSystem.Application.Authoring;
using TourSystem.Domain.Entities.Authoring;
using TourSystem.Infrastructure.Persistence;

namespace TourSystem.Infrastructure.Authoring;

/// <summary>Che cosa è successo provando a muovere un tour nel suo flusso.</summary>
public sealed record PublishOutcome(bool Done, string Status, IReadOnlyList<string> Problems)
{
    public static PublishOutcome Refused(params string[] problems) => new(false, "", problems);
}

/// <summary>
/// Il flusso di §7.1: <c>draft → review → scheduled → published</c>.
/// <para>
/// Il passaggio che conta è l'ultimo, perché è quello che non si disfa: da lì le
/// leg diventano immutabili e si cambiano solo con un amendment motivato (§5.2).
/// Per questo la pubblicazione non fa nulla se i controlli bloccanti di
/// <see cref="TourPublicationChecker"/> non passano — e per questo il secondo
/// staff che approva è una persona diversa da chi ha scritto il tour.
/// </para>
/// </summary>
public sealed class TourPublisher(
    TourSystemDbContext db,
    TourPublicationChecker checker,
    IAuditLog audit,
    ICurrentActorAccessor actor,
    TimeProvider clock)
{
    public async Task<PublishOutcome> SubmitForReviewAsync(
        int tourId, CancellationToken cancellationToken)
    {
        var tour = await db.Tours.SingleOrDefaultAsync(t => t.Id == tourId, cancellationToken)
            .ConfigureAwait(false);

        if (tour is null)
        {
            return PublishOutcome.Refused("Il tour non esiste.");
        }

        if (tour.Status != TourStatuses.Draft)
        {
            return PublishOutcome.Refused(
                $"Si manda in revisione un tour in bozza; questo è '{tour.Status}'.");
        }

        tour.Status = TourStatuses.Review;
        tour.RowVersion++;

        audit.Record("tour", AuditActions.Updated, tour.Id, tour.DivisionId,
            before: new { status = TourStatuses.Draft },
            after: new { status = TourStatuses.Review });

        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return new PublishOutcome(true, tour.Status, []);
    }

    /// <summary>
    /// Pubblica, o programma la pubblicazione se <paramref name="publishAt"/> è
    /// nel futuro. In tutti e due i casi i controlli bloccanti devono passare:
    /// programmare qualcosa di rotto significa solo scoprirlo più tardi, e da
    /// solo.
    /// </summary>
    public async Task<PublishOutcome> PublishAsync(
        int tourId, DateTime? publishAt, CancellationToken cancellationToken)
    {
        var tour = await db.Tours.SingleOrDefaultAsync(t => t.Id == tourId, cancellationToken)
            .ConfigureAwait(false);

        if (tour is null)
        {
            return PublishOutcome.Refused("Il tour non esiste.");
        }

        if (tour.Status is not (TourStatuses.Draft or TourStatuses.Review or TourStatuses.Scheduled))
        {
            return PublishOutcome.Refused(
                $"Un tour '{tour.Status}' non si pubblica di nuovo.");
        }

        var report = await checker.CheckAsync(tourId, cancellationToken).ConfigureAwait(false);

        if (report is null || !report.CanPublish)
        {
            return PublishOutcome.Refused(
                [.. report?.Blocking.Select(c => c.Message) ?? ["Il tour non esiste."]]);
        }

        var now = clock.GetUtcNow().UtcDateTime;
        var precedente = tour.Status;

        if (publishAt is { } quando && quando > now)
        {
            tour.Status = TourStatuses.Scheduled;
            tour.PublishAt = quando;
        }
        else
        {
            tour.Status = TourStatuses.Published;
            tour.PublishAt = null;
            tour.PublishedAt = now;
            tour.PublishedBy = actor.Current.Vid;
        }

        tour.RowVersion++;

        // Nell'audit finisce anche l'elenco dei parametri scostati: è la traccia
        // che, il giorno che qualcuno chiede «perché quel tour aveva venti
        // minuti invece di quindici», dice chi lo sapeva e quando.
        audit.Record("tour", AuditActions.Updated, tour.Id, tour.DivisionId,
            before: new { status = precedente },
            after: new
            {
                status = tour.Status,
                publish_at = tour.PublishAt,
                deviations = report.Deviations.Select(d => d.ToString()).ToArray(),
            });

        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return new PublishOutcome(true, tour.Status, []);
    }

    /// <summary>
    /// Riporta un tour indietro in bozza. Serve dopo una revisione andata male,
    /// e non è la stessa cosa che sospenderlo: un tour pubblicato non torna
    /// indietro, si sospende.
    /// </summary>
    public async Task<PublishOutcome> BackToDraftAsync(
        int tourId, CancellationToken cancellationToken)
    {
        var tour = await db.Tours.SingleOrDefaultAsync(t => t.Id == tourId, cancellationToken)
            .ConfigureAwait(false);

        if (tour is null)
        {
            return PublishOutcome.Refused("Il tour non esiste.");
        }

        if (tour.Status is not (TourStatuses.Review or TourStatuses.Scheduled))
        {
            return PublishOutcome.Refused(
                "Torna in bozza solo un tour in revisione o programmato. Un tour pubblicato "
                + "si sospende: i piloti lo hanno già visto.");
        }

        var precedente = tour.Status;
        tour.Status = TourStatuses.Draft;
        tour.PublishAt = null;
        tour.RowVersion++;

        audit.Record("tour", AuditActions.Updated, tour.Id, tour.DivisionId,
            before: new { status = precedente },
            after: new { status = TourStatuses.Draft });

        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return new PublishOutcome(true, tour.Status, []);
    }
}
