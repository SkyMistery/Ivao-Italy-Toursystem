namespace TourSystem.Application.Pireps;

/// <summary>
/// Una riga della coda di revisione. Porta con sé <b>chi la tiene e da quando</b>
/// (§7.6, punto 7): una coda che non lo mostra costringe a scoprirlo aprendo.
/// </summary>
public sealed record QueueEntry(
    int PirepId,
    int PilotVid,
    string Status,
    DateTime SubmittedAt,
    bool IsUnmatched,
    bool IsDiverted,
    int? TourId,
    string? TourName,
    int? LegNo,
    int? HeldByVid,
    DateTime? HeldSince,
    DateTime? LockExpiresAt);

/// <summary>Come è andata una presa in carico.</summary>
public enum TakeOutcome
{
    /// <summary>Preso: il token vale per rinnovare, rilasciare e decidere.</summary>
    Taken,

    /// <summary>
    /// È un PIREP del richiedente. Non è un errore da mostrare come tale: la
    /// coda non glielo deve nemmeno far vedere (ADR-033).
    /// </summary>
    Own,

    /// <summary>Ce l'ha un altro, e il lease non è ancora scaduto.</summary>
    HeldByOther,

    /// <summary>Non è più in coda: qualcuno l'ha già deciso, o il pilota l'ha ritirato.</summary>
    NotInQueue,

    NotFound,
}

/// <param name="Token">Valorizzato solo con <see cref="TakeOutcome.Taken"/>.</param>
public sealed record TakeResult(
    TakeOutcome Outcome,
    Guid? Token = null,
    int? HeldByVid = null,
    DateTime? HeldSince = null);

/// <summary>
/// Il lease della revisione (§7.6). Una revisione umana dura minuti e
/// attraversa più richieste HTTP: non si tiene aperta una transazione, si tiene
/// un lease <b>con scadenza</b>. Senza scadenza, il primo validatore che va a
/// cena blocca un PIREP per sempre.
/// </summary>
public static class ReviewLease
{
    public static readonly TimeSpan Duration = TimeSpan.FromMinutes(30);
}
