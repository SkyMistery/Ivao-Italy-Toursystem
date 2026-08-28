namespace TourSystem.Application.Identity;

/// <summary>
/// I claim che l'id_token di IVAO contiene davvero, verificati con un login
/// vero il 28/08/2026. I tre con prefisso <c>ivao.aero/</c> non sono standard
/// OIDC: sono estensioni della divisione IVAO, e non compaiono in nessuna
/// documentazione — se un giorno cambiassero nome, è qui che si vede.
/// </summary>
public static class IvaoClaimTypes
{
    /// <summary>Il VID.</summary>
    public const string Subject = "sub";

    public const string GivenName = "given_name";
    public const string FamilyName = "family_name";
    public const string Email = "email";

    /// <summary>Le cariche, separate da spazio: <c>"IT-AOA1 IT-T03"</c>.</summary>
    public const string StaffPositions = "ivao.aero/staff_positions";

    /// <summary>Il codice della divisione di appartenenza: <c>"IT"</c>.</summary>
    public const string Division = "ivao.aero/division";

    /// <summary>Permessi di rete IVAO. Non ci servono, ma arrivano.</summary>
    public const string Permissions = "ivao.aero/permissions";
}
