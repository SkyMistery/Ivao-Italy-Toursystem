using Microsoft.EntityFrameworkCore;
using TourSystem.Application.Auditing;
using TourSystem.Domain.Entities.Authoring;
using TourSystem.Infrastructure.Persistence;

namespace TourSystem.Infrastructure.Authoring;

/// <summary>Il testo di un tour in una lingua, come si modifica.</summary>
public sealed record TourText(string Lang, string? Subtitle, string? DescriptionHtml, string? RulesHtml);

/// <summary>
/// I testi di un tour, lingua per lingua. Sono la parte che decide se un tour si
/// puo' pubblicare: senza l'inglese il fallback cade nel vuoto (§9.6).
/// <para>
/// Il testo e' <b>versionato</b>: il regolamento di un tour cambia, e chi e'
/// stato giudicato in base alla versione precedente ha diritto che quella resti
/// distinguibile.
/// </para>
/// </summary>
public sealed class TourTextEditor(
    TourSystemDbContext db,
    IAuditLog audit,
    TimeProvider clock)
{
    public async Task<List<TourText>> LoadAsync(int tourId, CancellationToken cancellationToken) =>
        await db.TourTranslations
            .Where(t => t.TourId == tourId)
            .OrderBy(t => t.Lang)
            .Select(t => new TourText(t.Lang, t.Subtitle, t.DescriptionHtml, t.RulesHtml))
            .ToListAsync(cancellationToken).ConfigureAwait(false);

    public async Task SaveAsync(int tourId, TourText text, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(text);

        var tour = await db.Tours.SingleAsync(t => t.Id == tourId, cancellationToken).ConfigureAwait(false);

        var row = await db.TourTranslations
            .SingleOrDefaultAsync(t => t.TourId == tourId && t.Lang == text.Lang, cancellationToken)
            .ConfigureAwait(false);

        if (row is null)
        {
            row = new TourTranslation { TourId = tourId, Lang = text.Lang, Version = 0 };
            db.TourTranslations.Add(row);
        }

        row.Subtitle = Clean(text.Subtitle);
        row.DescriptionHtml = Clean(text.DescriptionHtml);
        row.RulesHtml = Clean(text.RulesHtml);
        row.Version++;
        row.UpdatedAt = clock.GetUtcNow().UtcDateTime;

        audit.Record("tour_translation", AuditActions.Updated, tourId, tour.DivisionId,
            after: new { lang = text.Lang, version = row.Version });

        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    private static string? Clean(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
