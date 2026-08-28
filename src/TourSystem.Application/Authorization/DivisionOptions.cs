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
    /// Se chi ha scritto un tour possa anche approvarlo. <b>Predefinito: no</b> —
    /// pubblicare è l'atto che non si disfa, e il secondo paio di occhi è ciò che
    /// separa un refuso da un tour che i piloti hanno già visto.
    /// <para>
    /// È un'impostazione, e non una regola fissa, perché una divisione piccola può
    /// avere <b>un solo tour manager</b>: lì la regola non proteggerebbe nessuno e
    /// impedirebbe soltanto di pubblicare. Chi la accende se ne assume la scelta, e
    /// l'audit registra comunque chi ha approvato — con l'autoapprovazione accesa,
    /// <c>created_by</c> e <c>reviewed_by</c> coincidono, e si vede.
    /// </para>
    /// <para>
    /// Con l'autoapprovazione <b>spenta</b> valgono due cose insieme: un tour passa
    /// per <c>review</c> prima di essere pubblicato, e chi lo pubblica non è il suo
    /// autore. Con l'autoapprovazione <b>accesa</b> cadono entrambe: un tour manager
    /// solo pubblica dalla bozza in un gesto. Vedi ADR-033.
    /// </para>
    /// </summary>
    public bool AllowSelfApproval { get; set; }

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
