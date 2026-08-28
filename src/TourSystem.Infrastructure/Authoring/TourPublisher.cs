using Microsoft.EntityFrameworkCore;
using TourSystem.Application.Auditing;
using TourSystem.Application.Authoring;
using TourSystem.Application.Authorization;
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
/// <see cref="TourPublicationChecker"/> non passano.
/// </para>
/// <para>
/// <b>Chi pubblica approva.</b> Non c'è un passo di approvazione separato: la
/// pubblicazione <i>è</i> l'approvazione, e chi la compie finisce in
/// <c>reviewed_by</c>. Se la divisione non consente l'autoapprovazione
/// (<see cref="DivisionOptions.AllowSelfApproval"/>, il predefinito) allora
/// valgono due condizioni insieme — il tour è passato per <c>review</c>, e chi
/// pubblica non è chi l'ha scritto. Se la consente, cadono entrambe: una
/// divisione con un solo tour manager pubblica dalla bozza. Vedi ADR-033.
/// </para>
/// </summary>
public sealed class TourPublisher(
    TourSystemDbContext db,
    TourPublicationChecker checker,
    DivisionOptions division,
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

        if (!division.AllowSelfApproval)
        {
            if (tour.Status == TourStatuses.Draft)
            {
                return PublishOutcome.Refused(
                    "Un tour in bozza si manda prima in revisione: la divisione chiede che a "
                    + "pubblicare sia qualcuno che non l'ha scritto, e la revisione è il momento "
                    + "in cui quel qualcuno lo guarda.");
            }

            // Se non sappiamo chi l'ha scritto non possiamo pretendere che sia un
            // altro a pubblicarlo: bloccare qui renderebbe impubblicabile ogni tour
            // nato prima che 'created_by' venisse popolato, e la regola diventerebbe
            // un ostacolo invece di una garanzia.
            if (tour.CreatedBy is { } autore
                && actor.Current.Vid is { } chiPubblica
                && autore == chiPubblica)
            {
                return PublishOutcome.Refused(
                    "Chi scrive un tour non lo approva: serve un secondo tour manager. Se la "
                    + "divisione ne ha uno solo, l'autoapprovazione si accende in configurazione "
                    + "(Division:AllowSelfApproval) — ed è una scelta che resta scritta.");
            }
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

        // Pubblicare è approvare, e l'approvazione va scritta: 'reviewed_by' e
        // 'reviewed_at' erano due colonne che lo schema aveva e nessuno riempiva.
        // L'ultimo che approva vince — la storia completa sta nell'audit.
        tour.ReviewedBy = actor.Current.Vid;
        tour.ReviewedAt = now;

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
                reviewed_by = tour.ReviewedBy,
                self_approved = tour.CreatedBy is { } a && tour.ReviewedBy is { } r && a == r,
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

        // L'approvazione decade con il ritorno in bozza: tenerla renderebbe
        // 'reviewed_by' la firma di qualcuno sotto un testo che è cambiato dopo.
        tour.ReviewedBy = null;
        tour.ReviewedAt = null;

        tour.RowVersion++;

        audit.Record("tour", AuditActions.Updated, tour.Id, tour.DivisionId,
            before: new { status = precedente },
            after: new { status = TourStatuses.Draft, reviewed_by = (int?)null });

        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return new PublishOutcome(true, tour.Status, []);
    }
}
