namespace TourSystem.Domain.Entities;

/// <summary>
/// Un membro IVAO visto da questo sistema. La chiave è il VID: non generiamo
/// identità, la riceviamo dal login IVAO.
/// </summary>
public sealed class AppUser
{
    public int Vid { get; init; }

    public string? FirstName { get; set; }
    public string? LastName { get; set; }
    public string? Email { get; set; }

    public int? DivisionId { get; set; }

    /// <summary>Lingua del feedback al pilota, non quella del validatore (§9.6).</summary>
    public string PreferredLang { get; set; } = "en";

    public DateTime? LastLoginAt { get; set; }

    /// <summary>Ultimo allineamento dall'API IVAO.</summary>
    public DateTime? SyncedAt { get; set; }

    public DateTime CreatedAt { get; init; }
}
