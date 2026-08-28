namespace TourSystem.Domain.Entities;

/// <summary>
/// Una carica IVAO vista all'ultimo login (§4.1). Non è storia: è una
/// fotografia. Chi lascia una carica la perde da qui, ed è così che perde il
/// ruolo senza che nessuno debba revocarglielo.
/// </summary>
public sealed class StaffPosition
{
    public required int Vid { get; init; }

    /// <summary>Il codice come lo dà IVAO, es. <c>IT-FOA3</c>.</summary>
    public required string PositionCode { get; init; }

    public DateTime SeenAt { get; set; }
}
