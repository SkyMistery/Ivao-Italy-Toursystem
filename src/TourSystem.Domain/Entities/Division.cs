namespace TourSystem.Domain.Entities;

/// <summary>
/// La divisione a cui appartiene questa istanza. Una sola per deployment
/// (ADR-002): il campo esiste ovunque serva vincolare, non a isolare.
/// </summary>
public sealed class Division
{
    public int Id { get; init; }

    /// <summary>Codice IVAO della divisione, es. <c>IT</c>.</summary>
    public required string Code { get; init; }

    public required string Name { get; set; }

    /// <summary>Fuso IANA, es. <c>Europe/Rome</c>. Le ricorrenze lo usano (§7.5.1).</summary>
    public string Timezone { get; set; } = "UTC";

    /// <summary>Configurazione di divisione. Payload opaco: non ci si filtra sopra (§6.1).</summary>
    public string SettingsJson { get; set; } = "{}";

    /// <summary>UTC.</summary>
    public DateTime CreatedAt { get; init; }
}
