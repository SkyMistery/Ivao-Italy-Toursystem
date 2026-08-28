using Microsoft.EntityFrameworkCore;
using TourSystem.Application.Authorization;
using TourSystem.Application.Identity;
using TourSystem.Application.Localization;
using TourSystem.Infrastructure.Persistence;

namespace TourSystem.Infrastructure.Identity;

internal sealed class UserPreferences(
    TourSystemDbContext db,
    DivisionOptions division) : IUserPreferences
{
    public async Task SetLanguageAsync(int vid, string language, CancellationToken cancellationToken)
    {
        var user = await db.Users
            .SingleOrDefaultAsync(u => u.Vid == vid, cancellationToken).ConfigureAwait(false);

        if (user is null)
        {
            return;
        }

        // Si conserva solo una lingua attiva nella divisione: la colonna e'
        // VARCHAR(5) e il valore serve a scegliere un template, non a ricordare
        // cosa aveva scritto il browser.
        user.PreferredLang = SupportedLanguages.Resolve(
            language, SupportedLanguages.Normalise(division.Languages));

        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }
}
