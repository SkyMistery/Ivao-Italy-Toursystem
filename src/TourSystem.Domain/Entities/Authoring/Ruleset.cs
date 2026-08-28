namespace TourSystem.Domain.Entities.Authoring;

/// <summary>
/// L'identità stabile di un regolamento, a cui i tour puntano. Le regole vivono
/// nelle <see cref="RulesetVersion"/>, che sono immutabili: è così che «le
/// regole si cambiano in avanti» smette di essere un'intenzione (ADR-015).
/// </summary>
public sealed class Ruleset
{
    public int Id { get; init; }
    public required int DivisionId { get; init; }
    public required string Name { get; set; }

    /// <summary><c>division</c> · <c>tour</c> · <c>leg</c>.</summary>
    public required string Scope { get; init; }

    /// <summary>Ereditarietà: un ruleset di tour parte da quello di divisione (§3.4).</summary>
    public int? ParentId { get; set; }
}

/// <summary>
/// Una versione di regolamento. Non si modifica: se ne pubblica un'altra. Il
/// PIREP congela quale versione lo giudica al momento della presa in carico.
/// </summary>
public sealed class RulesetVersion
{
    public int Id { get; init; }
    public required int RulesetId { get; init; }
    public required int Version { get; init; }

    public required string PayloadJson { get; set; }
    public short PayloadSchemaVersion { get; set; } = 1;

    /// <summary>Da quando vale. Le regole valgono in avanti, mai all'indietro (§11.4).</summary>
    public DateTime EffectiveFrom { get; set; }

    /// <summary>Una sola corrente per ruleset, e a garantirlo è una colonna generata.</summary>
    public bool IsCurrent { get; set; }

    public int? CreatedBy { get; init; }
    public DateTime CreatedAt { get; init; }
}
