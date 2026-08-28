namespace TourSystem.Application.Auditing;

/// <summary>Chi sta agendo, e da dove. Il Web lo ricava dalla richiesta HTTP.</summary>
/// <param name="Vid">Il VID di chi agisce, oppure <c>null</c> se ad agire è il sistema.</param>
/// <param name="Ip">L'indirizzo in forma binaria, o <c>null</c> fuori da una richiesta.</param>
public sealed record AuditActor(int? Vid, byte[]? Ip)
{
    public static readonly AuditActor System = new(null, null);
}

/// <summary>
/// L'attore corrente. Sta in Application come contratto perché Infrastructure
/// non deve sapere che esiste una richiesta HTTP.
/// </summary>
public interface ICurrentActorAccessor
{
    AuditActor Current { get; }
}

/// <summary>
/// Scrive su <c>audit_log</c>. Le righe si accodano al <c>DbContext</c> e
/// vengono salvate <b>insieme</b> alla modifica che descrivono: un audit che si
/// possa salvare da solo è un audit che prima o poi racconta una cosa mai
/// avvenuta.
/// </summary>
public interface IAuditLog
{
    void Record(
        string entity,
        string action,
        long? entityId = null,
        int? divisionId = null,
        object? before = null,
        object? after = null,
        int? actorVidOverride = null);
}

/// <summary>I verbi ammessi. Stringhe corte: la colonna è VARCHAR(32).</summary>
public static class AuditActions
{
    public const string Created = "created";
    public const string Updated = "updated";
    public const string Deleted = "deleted";
    public const string RoleGranted = "role_granted";
    public const string RoleRevoked = "role_revoked";
}
