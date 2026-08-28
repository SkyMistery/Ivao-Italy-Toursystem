using Microsoft.EntityFrameworkCore;
using TourSystem.Application.Authorization;
using TourSystem.Application.Identity;
using TourSystem.Domain.Entities;
using TourSystem.Infrastructure.Persistence;

namespace TourSystem.Infrastructure.Identity;

/// <summary>
/// Allinea utente, cariche e ruoli a ogni login. Il punto dell'esercizio è la
/// riconciliazione: chi perde una carica perde il ruolo <b>senza che nessuno
/// debba revocarglielo</b> (ADR-006), e i ruoli assegnati a mano non vengono
/// toccati mai — sono l'unica risposta ai casi che le cariche non coprono.
/// </summary>
internal sealed class LoginProvisioner(
    TourSystemDbContext db,
    DivisionOptions division,
    TimeProvider clock) : ILoginProvisioner
{
    public async Task<IReadOnlySet<string>> ProvisionAsync(
        LoginIdentity identity,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(identity);

        var now = clock.GetUtcNow().UtcDateTime;

        var divisionRow = await db.Divisions
            .SingleOrDefaultAsync(d => d.Code == division.Code, cancellationToken)
            .ConfigureAwait(false)
            ?? throw new InvalidOperationException(
                $"La divisione '{division.Code}' non esiste nel database. " +
                "Va creata all'avvio: senza di lei nessun ruolo può essere assegnato.");

        await UpsertUserAsync(identity, divisionRow, now, cancellationToken).ConfigureAwait(false);
        await SyncStaffPositionsAsync(identity, now, cancellationToken).ConfigureAwait(false);

        var derived = StaffPositionRoleMapper.Derive(identity.StaffPositions, division.RoleMapping);
        var active = await ReconcileRolesAsync(
            identity.Vid, divisionRow.Id, derived.Granted, now, cancellationToken).ConfigureAwait(false);

        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return TourSystemRoles.Expand(active);
    }

    private async Task UpsertUserAsync(
        LoginIdentity identity, Division divisionRow, DateTime now, CancellationToken ct)
    {
        var user = await db.Users
            .SingleOrDefaultAsync(u => u.Vid == identity.Vid, ct).ConfigureAwait(false);

        if (user is null)
        {
            user = new AppUser { Vid = identity.Vid, CreatedAt = now };
            db.Users.Add(user);
        }

        user.FirstName = identity.FirstName;
        user.LastName = identity.LastName;
        user.Email = identity.Email;
        user.LastLoginAt = now;
        user.SyncedAt = now;

        // Si registra l'appartenenza solo se è la divisione di questa istanza:
        // un membro di un'altra divisione può entrare e volare i tour, ma non
        // "appartiene" qui, e non deve poter derivare ruoli.
        user.DivisionId = string.Equals(identity.DivisionCode, division.Code, StringComparison.OrdinalIgnoreCase)
            ? divisionRow.Id
            : null;
    }

    private async Task SyncStaffPositionsAsync(
        LoginIdentity identity, DateTime now, CancellationToken ct)
    {
        var stored = await db.StaffPositions
            .Where(p => p.Vid == identity.Vid)
            .ToListAsync(ct).ConfigureAwait(false);

        foreach (var gone in stored.Where(p => !identity.StaffPositions.Contains(p.PositionCode, StringComparer.OrdinalIgnoreCase)))
        {
            db.StaffPositions.Remove(gone);
        }

        foreach (var code in identity.StaffPositions)
        {
            var existing = stored.Find(p => string.Equals(p.PositionCode, code, StringComparison.OrdinalIgnoreCase));
            if (existing is null)
            {
                db.StaffPositions.Add(new StaffPosition { Vid = identity.Vid, PositionCode = code, SeenAt = now });
            }
            else
            {
                existing.SeenAt = now;
            }
        }
    }

    private async Task<List<string>> ReconcileRolesAsync(
        int vid, int divisionId, IReadOnlySet<string> derived, DateTime now, CancellationToken ct)
    {
        var active = await db.UserRoles
            .Where(r => r.Vid == vid && r.DivisionId == divisionId && r.RevokedAt == null)
            .ToListAsync(ct).ConfigureAwait(false);

        foreach (var role in active.Where(r => r.Source == UserRoleSources.StaffPosition
                                               && !derived.Contains(r.Role)))
        {
            // La carica non c'è più: il ruolo si revoca, non si cancella. La
            // colonna generata active_key diventa NULL e smette di occupare
            // l'unicità, così lo stesso ruolo si può riassegnare domani.
            role.RevokedAt = now;
        }

        foreach (var role in derived.Where(role => !active.Any(
                     r => r.Source == UserRoleSources.StaffPosition && r.Role == role)))
        {
            db.UserRoles.Add(new UserRole
            {
                Vid = vid,
                DivisionId = divisionId,
                Role = role,
                Source = UserRoleSources.StaffPosition,
                SourceRef = string.Join(' ', derived),
                GrantedAt = now,
            });
        }

        return active
            .Where(r => r.RevokedAt is null)
            .Select(r => r.Role)
            .Union(derived, StringComparer.Ordinal)
            .ToList();
    }
}
