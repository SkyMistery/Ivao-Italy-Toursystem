namespace TourSystem.Domain.Entities;

/// <summary>
/// Una riga di <c>audit_log</c>. «Tutto è audit: nessuna cancellazione fisica,
/// ogni cambio di stato ha autore» (§3, principio 13).
/// </summary>
public sealed class AuditEntry
{
    public long Id { get; init; }

    /// <summary>UTC. Sta dentro la chiave primaria: la tabella è partizionabile per data.</summary>
    public DateTime At { get; init; }

    public int? DivisionId { get; init; }

    /// <summary>
    /// Chi ha agito. <c>null</c> quando ad agire è il sistema — la derivazione
    /// dei ruoli dalle cariche non ha un autore umano, ed è giusto che si veda.
    /// </summary>
    public int? ActorVid { get; init; }

    /// <summary>La tabella toccata, es. <c>user_role</c>.</summary>
    public required string Entity { get; init; }

    public long? EntityId { get; init; }

    public required string Action { get; init; }

    public string? BeforeJson { get; init; }
    public string? AfterJson { get; init; }

    /// <summary>Indirizzo in forma binaria: 4 byte per IPv4, 16 per IPv6.</summary>
    public byte[]? Ip { get; init; }
}
