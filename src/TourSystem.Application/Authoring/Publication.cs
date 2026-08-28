namespace TourSystem.Application.Authoring;

/// <summary>Quanto pesa un controllo prima della pubblicazione.</summary>
public enum PublicationSeverity
{
    /// <summary>Non si pubblica finché non è risolto.</summary>
    Blocking,

    /// <summary>Si può pubblicare, ma qualcuno deve averlo visto.</summary>
    Warning,

    /// <summary>
    /// Nessuna macchina può dire se è a posto: si ricorda e basta. È il caso
    /// della regola 8 di §11bis.
    /// </summary>
    Reminder,
}

public sealed record PublicationCheck(string Code, string Message, PublicationSeverity Severity);

/// <summary>
/// Un parametro che questo tour cambia rispetto al default di divisione. Non è
/// un errore — ADR-027 dice che i numeri del regolamento sono parametri — ma
/// <b>va pubblicato nel regolamento del tour</b>, e nessuno può verificarlo per
/// noi.
/// </summary>
public sealed record ParameterDeviation(string Parameter, string DivisionDefault, string TourValue)
{
    public override string ToString() => $"{Parameter}: {DivisionDefault} → {TourValue}";
}

/// <summary>
/// Che cosa succede se si prova a pubblicare questo tour. Si guarda prima, come
/// l'anteprima dell'importazione: pubblicare è la cosa che si disfa peggio.
/// </summary>
public sealed record PublicationReport(
    string Slug,
    string Status,
    IReadOnlyList<PublicationCheck> Checks,
    IReadOnlyList<ParameterDeviation> Deviations)
{
    public bool CanPublish => !Checks.Any(c => c.Severity == PublicationSeverity.Blocking);

    public IEnumerable<PublicationCheck> Blocking =>
        Checks.Where(c => c.Severity == PublicationSeverity.Blocking);
}
