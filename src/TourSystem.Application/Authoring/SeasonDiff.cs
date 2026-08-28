namespace TourSystem.Application.Authoring;

/// <summary>Che cosa succederebbe a una riga se si importasse.</summary>
public enum ChangeKind
{
    /// <summary>Non c'è nel database: verrebbe creata.</summary>
    Create,

    /// <summary>C'è, e il file la cambia.</summary>
    Update,

    /// <summary>C'è, e il file dice la stessa cosa. Reimportare non fa nulla.</summary>
    Unchanged,

    /// <summary>
    /// C'è nel database ma <b>non</b> nel file. Non si cancella niente in
    /// automatico: si dice, e decide una persona.
    /// </summary>
    Missing,
}

/// <summary>Un campo che cambia, con il prima e il dopo, da mostrare a schermo.</summary>
public sealed record FieldChange(string Field, string? Before, string? After)
{
    public override string ToString() => $"{Field}: {Before ?? "—"} → {After ?? "—"}";
}

public sealed record TourChange(
    ChangeKind Kind,
    string Slug,
    string Name,
    string? Status,
    IReadOnlyList<FieldChange> Fields);

public sealed record LegChange(
    ChangeKind Kind,
    string TourSlug,
    int LegNo,
    string Route,
    IReadOnlyList<FieldChange> Fields);

/// <summary>
/// L'anteprima: che cosa cambierebbe se si importasse questo file (ADR-028).
/// <para>
/// È il pezzo che rende l'importazione ripetibile senza paura. Reimportare lo
/// stesso file non deve fare niente, e chi guarda deve poterlo vedere
/// <b>prima</b> — non scoprirlo dopo, contando le righe.
/// </para>
/// </summary>
public sealed record SeasonDiff(
    bool SeasonExists,
    IReadOnlyList<TourChange> Tours,
    IReadOnlyList<LegChange> Legs)
{
    public int Created => Tours.Count(t => t.Kind == ChangeKind.Create)
                          + Legs.Count(l => l.Kind == ChangeKind.Create);

    public int Updated => Tours.Count(t => t.Kind == ChangeKind.Update)
                          + Legs.Count(l => l.Kind == ChangeKind.Update);

    public int Unchanged => Tours.Count(t => t.Kind == ChangeKind.Unchanged)
                            + Legs.Count(l => l.Kind == ChangeKind.Unchanged);

    /// <summary>
    /// Righe che stanno nel database e non nel file. Non è un errore — un file
    /// può descrivere un pezzo di stagione — ma va guardato: è anche la forma
    /// che ha una cancellazione fatta per sbaglio.
    /// </summary>
    public int Missing => Tours.Count(t => t.Kind == ChangeKind.Missing)
                          + Legs.Count(l => l.Kind == ChangeKind.Missing);

    /// <summary>Reimportare lo stesso file non cambia niente: è la prova dell'idempotenza.</summary>
    public bool ChangesNothing => Created == 0 && Updated == 0;
}
