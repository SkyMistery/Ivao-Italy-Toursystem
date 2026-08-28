namespace TourSystem.Domain.Entities.Authoring;

/// <summary>
/// Una modifica a una leg dopo la pubblicazione (§5.2). Da quel momento le leg
/// sono immutabili: si cambiano <b>solo</b> così, con il prima, il dopo e un
/// motivo scritto — perché chi ha volato quella leg ha diritto di sapere che
/// cos'è cambiato sotto i suoi piedi, e chi decide ha diritto di sapere perché.
/// </summary>
public sealed class LegAmendment
{
    public int Id { get; init; }
    public required int LegId { get; init; }

    public required string BeforeJson { get; init; }
    public required string AfterJson { get; init; }

    /// <summary>Obbligatorio: la colonna è NOT NULL, e non per caso.</summary>
    public required string Reason { get; init; }

    public required int AppliedBy { get; init; }
    public DateTime AppliedAt { get; init; }
}
