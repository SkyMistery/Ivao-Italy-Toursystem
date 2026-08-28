using System.Text.Json;
using TourSystem.Application.Auditing;
using TourSystem.Domain.Entities;
using TourSystem.Infrastructure.Persistence;

namespace TourSystem.Infrastructure.Auditing;

internal sealed class AuditLog(
    TourSystemDbContext db,
    ICurrentActorAccessor actor,
    TimeProvider clock) : IAuditLog
{
    /// <summary>
    /// Le colonne hanno <c>CHECK (json_valid(...))</c>: quello che scriviamo
    /// dev'essere JSON valido o è il server a rifiutare la riga. Nessun
    /// carattere non ASCII scappato, così i dump restano leggibili.
    /// </summary>
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    public void Record(
        string entity,
        string action,
        long? entityId = null,
        int? divisionId = null,
        object? before = null,
        object? after = null,
        int? actorVidOverride = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(entity);
        ArgumentException.ThrowIfNullOrWhiteSpace(action);

        var current = actor.Current;

        db.AuditEntries.Add(new AuditEntry
        {
            At = clock.GetUtcNow().UtcDateTime,
            DivisionId = divisionId,
            ActorVid = actorVidOverride ?? current.Vid,
            Entity = entity,
            EntityId = entityId,
            Action = action,
            BeforeJson = Serialize(before),
            AfterJson = Serialize(after),
            Ip = current.Ip,
        });
    }

    private static string? Serialize(object? value) =>
        value is null ? null : JsonSerializer.Serialize(value, JsonOptions);
}

/// <summary>
/// Attore vuoto, per i contesti senza richiesta: job in background, prove,
/// riga di comando. Il sistema che agisce da solo non ha un VID.
/// </summary>
public sealed class SystemActorAccessor : ICurrentActorAccessor
{
    public AuditActor Current => AuditActor.System;
}
