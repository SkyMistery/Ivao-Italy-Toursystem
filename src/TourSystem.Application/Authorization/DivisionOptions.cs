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

    /// <summary>
    /// Le lingue dell'interfaccia dichiarate dalla divisione. L'inglese non serve
    /// dichiararlo e non si può togliere: vedi <see cref="Localization.SupportedLanguages"/>.
    /// </summary>
    public IList<string> Languages { get; init; } = [];

    /// <summary>Le regole di §4.1, nell'ordine in cui vanno applicate.</summary>
    public IList<RoleMappingRule> RoleMapping { get; init; } = [];

    /// <summary>
    /// VID che ricevono <c>division_admin</c> all'avvio, come <b>assegnazione
    /// manuale</b> — la strada che §4.1 prevede per «i casi che le cariche non
    /// coprono, come l'autore del sistema». Non è un meccanismo a parte: sono
    /// righe di <c>user_role</c> con <c>source='manual'</c>, tracciate
    /// nell'audit e revocabili.
    /// <para>
    /// Togliere un VID da questa lista <b>revoca</b> il ruolo al riavvio
    /// successivo: è una porta che si chiude da sé, non un giro di sola andata.
    /// Finché la lista non è vuota, l'avvio lo dice con un warning.
    /// </para>
    /// </summary>
    public IList<int> BootstrapAdmins { get; init; } = [];
}
