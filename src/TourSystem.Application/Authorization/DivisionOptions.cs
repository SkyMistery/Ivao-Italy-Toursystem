namespace TourSystem.Application.Authorization;

/// <summary>
/// L'identità della divisione è configurazione, non codice (§9.5): chi forka il
/// progetto cambia questo blocco e ha il proprio sistema.
/// </summary>
public sealed class DivisionOptions
{
    public const string SectionName = "Division";

    public string Code { get; set; } = "IT";
    public string Name { get; set; } = "IVAO Italy";
    public string Timezone { get; set; } = "Europe/Rome";

    /// <summary>Le regole di §4.1, nell'ordine in cui vanno applicate.</summary>
    public IList<RoleMappingRule> RoleMapping { get; init; } = [];
}
