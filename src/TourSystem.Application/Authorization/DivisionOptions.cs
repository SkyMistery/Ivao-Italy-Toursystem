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

    /// <summary>
    /// I valori di regolamento validi per tutta la divisione. Un tour può
    /// scostarsene (ADR-027), ma quando lo fa <b>deve pubblicarlo nel proprio
    /// regolamento</b> (§11bis, regola 8): è l'unica regola che nessuna macchina
    /// può verificare, e l'unica cosa che si può fare è ricordarla a chi
    /// pubblica, mostrandogli l'elenco di ciò che il suo tour cambia.
    /// </summary>
    public DivisionDefaults Defaults { get; init; } = new();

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

/// <summary>
/// I default di divisione. I valori iniziali sono quelli che lo schema mette
/// come <c>DEFAULT</c> sulle colonne del tour: partire da lì significa che il
/// codice e il database dicono la stessa cosa finché la divisione non decide
/// altrimenti.
/// </summary>
public sealed class DivisionDefaults
{
    /// <summary>RR1: giorni per riportare una leg.</summary>
    public int ReportDeadlineDays { get; set; } = 7;

    /// <summary><c>warn</c> avvisa, <c>block</c> rifiuta.</summary>
    public string ReportDeadlineMode { get; set; } = "warn";

    /// <summary>§7.2.2: tolleranza dopo un reject, in minuti.</summary>
    public int RejectGraceMinutes { get; set; } = 720;

    /// <summary>ADR-042: la diversion è permessa di default.</summary>
    public bool AllowDiversion { get; set; } = true;

    /// <summary>Sette giorni: chi vola il mercoledì sera riprende il venerdì.</summary>
    public int DiversionMaxGapHours { get; set; } = 168;
}
