using Microsoft.EntityFrameworkCore;
using TourSystem.Application.Auditing;
using TourSystem.Application.Authorization;
using TourSystem.Application.Identity;
using TourSystem.Application.Localization;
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
    IAuditLog audit,
    TimeProvider clock) : ILoginProvisioner
{
    public async Task<ProvisionedUser> ProvisionAsync(
        LoginIdentity identity,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(identity);

        var now = clock.GetUtcNow().UtcDateTime;

        // Due salvataggi servono — le righe di ruolo devono esistere prima che
        // l'audit possa citarne l'id — ma devono restare un atto solo: un ruolo
        // senza la sua riga di audit è esattamente ciò che l'audit deve rendere
        // impossibile. Se una transazione è già aperta (i test, un caso d'uso
        // più grande) ci si accoda, senza aprirne una annidata.
        var ownsTransaction = db.Database.CurrentTransaction is null;
        var transaction = ownsTransaction
            ? await db.Database.BeginTransactionAsync(cancellationToken).ConfigureAwait(false)
            : null;

        try
        {
            var divisionRow = await db.Divisions
                .SingleOrDefaultAsync(d => d.Code == division.Code, cancellationToken)
                .ConfigureAwait(false)
                ?? throw new InvalidOperationException(
                    $"La divisione '{division.Code}' non esiste nel database. " +
                    "Va creata all'avvio: senza di lei nessun ruolo può essere assegnato.");

            var user = await UpsertUserAsync(identity, divisionRow, now, cancellationToken).ConfigureAwait(false);
            await SyncStaffPositionsAsync(identity, now, cancellationToken).ConfigureAwait(false);

            var derived = StaffPositionRoleMapper.Derive(identity.StaffPositions, division.RoleMapping);
            var (granted, revoked, active) = await ReconcileRolesAsync(
                identity.Vid, divisionRow.Id, derived, now, cancellationToken).ConfigureAwait(false);

            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

            RecordRoleChanges(divisionRow.Id, granted, revoked);

            if (granted.Count > 0 || revoked.Count > 0)
            {
                await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            }

            if (transaction is not null)
            {
                await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
            }

            return new ProvisionedUser(
                TourSystemRoles.Expand(active),
                SupportedLanguages.Resolve(
                    user.PreferredLang, SupportedLanguages.Normalise(division.Languages)));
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
    /// L'attore è il sistema, non chi sta entrando: nessuno ha <i>deciso</i> questi
    /// ruoli, li ha prodotti una carica. L'IP invece resta quello del login, ed
    /// è ciò che lega la riga al momento in cui è successo.
    /// </summary>
    private void RecordRoleChanges(
        int divisionId, List<UserRole> granted, List<UserRole> revoked)
    {
        foreach (var role in granted)
        {
            audit.Record(
                entity: "user_role",
                action: AuditActions.RoleGranted,
                entityId: role.Id,
                divisionId: divisionId,
                after: new
                {
                    vid = role.Vid,
                    role = role.Role,
                    source = role.Source,
                    source_ref = role.SourceRef,
                });
        }

        foreach (var role in revoked)
        {
            audit.Record(
                entity: "user_role",
                action: AuditActions.RoleRevoked,
                entityId: role.Id,
                divisionId: divisionId,
                before: new
                {
                    vid = role.Vid,
                    role = role.Role,
                    source = role.Source,
                    source_ref = role.SourceRef,
                },
                after: new
                {
                    revoked_at = role.RevokedAt,
                    cause = "carica non più presente al login",
                });
        }
    }

    private async Task<AppUser> UpsertUserAsync(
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

        return user;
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

    private async Task<(List<UserRole> Granted, List<UserRole> Revoked, List<string> Active)> ReconcileRolesAsync(
        int vid, int divisionId, RoleDerivation derived, DateTime now, CancellationToken ct)
    {
        // Scaduto non è attivo. La colonna expires_at esiste nello schema per le
        // assegnazioni manuali a termine (§4.1): ignorarla darebbe ruoli che il
        // database considera finiti.
        var active = await db.UserRoles
            .Where(r => r.Vid == vid && r.DivisionId == divisionId
                        && r.RevokedAt == null
                        && (r.ExpiresAt == null || r.ExpiresAt > now))
            .ToListAsync(ct).ConfigureAwait(false);

        var revoked = active
            .Where(r => r.Source == UserRoleSources.StaffPosition && !derived.Granted.Contains(r.Role))
            .ToList();

        foreach (var role in revoked)
        {
            // La carica non c'è più: il ruolo si revoca, non si cancella. La
            // colonna generata active_key diventa NULL e smette di occupare
            // l'unicità, così lo stesso ruolo si può riassegnare domani.
            role.RevokedAt = now;
        }

        var granted = derived.Granted
            .Where(role => !active.Any(r => r.Source == UserRoleSources.StaffPosition && r.Role == role))
            .Select(role => new UserRole
            {
                Vid = vid,
                DivisionId = divisionId,
                Role = role,
                Source = UserRoleSources.StaffPosition,
                SourceRef = derived.GrantedBy.GetValueOrDefault(role),
                GrantedAt = now,
            })
            .ToList();

        db.UserRoles.AddRange(granted);

        var stillActive = active
            .Where(r => r.RevokedAt is null)
            .Select(r => r.Role)
            .Union(derived.Granted, StringComparer.Ordinal)
            .ToList();

        return (granted, revoked, stillActive);
    }
}
