using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using TourSystem.Application.Auditing;
using TourSystem.Application.Authorization;
using TourSystem.Domain.Entities;
using TourSystem.Infrastructure.Persistence;

namespace TourSystem.Infrastructure.Identity;

/// <summary>
/// Allinea all'avvio i <c>division_admin</c> dichiarati in configurazione
/// (<c>Division:BootstrapAdmins</c>). Serve a un caso solo: poter usare il
/// sistema quando nessuno ha ancora una carica che dia il ruolo — in sviluppo
/// sempre, in produzione il primo giorno.
/// <para>
/// È un'assegnazione manuale a tutti gli effetti (§4.1), non una scorciatoia:
/// <c>source='manual'</c>, motivo scritto, riga di audit. Il marcatore
/// <c>source_ref='bootstrap'</c> distingue queste righe da quelle che un giorno
/// assegnerà un amministratore dall'interfaccia, così togliere un VID dalla
/// lista revoca la sua e <b>solo</b> la sua.
/// </para>
/// </summary>
public sealed partial class BootstrapAdminReconciler(
    TourSystemDbContext db,
    DivisionOptions division,
    IAuditLog audit,
    TimeProvider clock,
    ILogger<BootstrapAdminReconciler> logger)
{
    /// <summary>Il valore in <c>user_role.source_ref</c> che marca queste righe.</summary>
    public const string Marker = "bootstrap";

    public async Task ReconcileAsync(CancellationToken cancellationToken)
    {
        var wanted = division.BootstrapAdmins.Distinct().ToList();

        var divisionRow = await db.Divisions
            .SingleOrDefaultAsync(d => d.Code == division.Code, cancellationToken)
            .ConfigureAwait(false)
            ?? throw new InvalidOperationException(
                $"La divisione '{division.Code}' non esiste: va creata prima dei bootstrap admin.");

        var existing = await db.UserRoles
            .Where(r => r.DivisionId == divisionRow.Id
                        && r.Source == UserRoleSources.Manual
                        && r.SourceRef == Marker
                        && r.RevokedAt == null)
            .ToListAsync(cancellationToken).ConfigureAwait(false);

        var now = clock.GetUtcNow().UtcDateTime;
        var added = new List<UserRole>();
        var removed = existing.Where(r => !wanted.Contains(r.Vid)).ToList();

        foreach (var role in removed)
        {
            role.RevokedAt = now;
        }

        foreach (var vid in wanted.Where(vid => !existing.Any(r => r.Vid == vid)))
        {
            // La FK vuole un utente: chi non ha mai fatto login non ce l'ha
            // ancora. Si crea la riga minima, che il primo accesso completerà.
            if (!await db.Users.AnyAsync(u => u.Vid == vid, cancellationToken).ConfigureAwait(false))
            {
                db.Users.Add(new AppUser { Vid = vid, DivisionId = divisionRow.Id, CreatedAt = now });
            }

            var role = new UserRole
            {
                Vid = vid,
                DivisionId = divisionRow.Id,
                Role = TourSystemRoles.DivisionAdmin,
                Source = UserRoleSources.Manual,
                SourceRef = Marker,
                Reason = "Division:BootstrapAdmins nella configurazione",
                GrantedAt = now,
            };

            db.UserRoles.Add(role);
            added.Add(role);
        }

        if (added.Count == 0 && removed.Count == 0)
        {
            WarnIfConfigured(wanted);
            return;
        }

        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        foreach (var role in added)
        {
            audit.Record(
                entity: "user_role",
                action: AuditActions.RoleGranted,
                entityId: role.Id,
                divisionId: divisionRow.Id,
                after: new
                {
                    vid = role.Vid,
                    role = role.Role,
                    source = role.Source,
                    source_ref = role.SourceRef,
                    reason = role.Reason,
                });
        }

        foreach (var role in removed)
        {
            audit.Record(
                entity: "user_role",
                action: AuditActions.RoleRevoked,
                entityId: role.Id,
                divisionId: divisionRow.Id,
                before: new { vid = role.Vid, role = role.Role, source_ref = role.SourceRef },
                after: new { revoked_at = role.RevokedAt, cause = "VID tolto da Division:BootstrapAdmins" });
        }

        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        LogReconciled(logger, added.Count, removed.Count);
        WarnIfConfigured(wanted);
    }

    /// <summary>
    /// Il warning esce a ogni avvio finché la lista non è vuota. È l'unico
    /// modo perché una porta di servizio non diventi permanente per distrazione.
    /// </summary>
    private void WarnIfConfigured(List<int> wanted)
    {
        if (wanted.Count > 0)
        {
            LogStillConfigured(logger, string.Join(", ", wanted));
        }
    }

    [LoggerMessage(
        Level = LogLevel.Information,
        Message = "Bootstrap admin allineati: {Added} concessi, {Removed} revocati.")]
    private static partial void LogReconciled(ILogger logger, int added, int removed);

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "Division:BootstrapAdmins è valorizzata: i VID {Vids} hanno division_admin "
                  + "per configurazione, non per carica IVAO. Svuotare la lista quando la "
                  + "divisione ha un amministratore vero.")]
    private static partial void LogStillConfigured(ILogger logger, string vids);
}
