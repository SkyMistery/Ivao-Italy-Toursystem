namespace TourSystem.Domain.Entities;

/// <summary>
/// Ruolo locale, di norma derivato da una carica IVAO (ADR-006). Non si cancella:
/// si revoca, e la revoca esce dal vincolo di unicità sul ruolo attivo.
/// </summary>
public sealed class UserRole
{
    public int Id { get; init; }

    public required int Vid { get; init; }
    public required int DivisionId { get; init; }
    public required string Role { get; init; }

    /// <summary><c>staff_position</c> oppure <c>manual</c>.</summary>
    public required string Source { get; init; }

    /// <summary>La carica da cui deriva, es. <c>IT-FOA3</c>.</summary>
    public string? SourceRef { get; init; }

    public string? Reason { get; init; }
    public int? GrantedBy { get; init; }
    public DateTime GrantedAt { get; init; }
    public DateTime? ExpiresAt { get; set; }
    public DateTime? RevokedAt { get; set; }

    /// <summary>
    /// Colonna generata STORED dal server: vale <c>vid|division|role</c> finché il
    /// ruolo è attivo, NULL dopo la revoca. È lei a rendere impossibile un doppio
    /// ruolo attivo — non un controllo applicativo. Sola lettura.
    /// </summary>
    public string? ActiveKey { get; private set; }
}
