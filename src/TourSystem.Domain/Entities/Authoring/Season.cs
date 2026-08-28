namespace TourSystem.Domain.Entities.Authoring;

/// <summary>
/// Il contenitore dei tour di un anno. «La stagione successiva si prepara qui»
/// è il valore di F1: una stagione si clona e si riempie.
/// </summary>
public sealed class Season
{
    public int Id { get; init; }
    public required int DivisionId { get; init; }

    public required short Year { get; init; }
    public required string Name { get; set; }

    /// <summary><see cref="SeasonStatuses"/>.</summary>
    public string Status { get; set; } = SeasonStatuses.Planning;

    public int? CreatedBy { get; init; }
    public DateTime CreatedAt { get; init; }
}

/// <summary>I valori che <c>ck_season_status</c> ammette.</summary>
public static class SeasonStatuses
{
    public const string Planning = "planning";
    public const string Published = "published";

    /// <summary>
    /// ⚠️ Una stagione non si archivia se un tour multistagionale nato lì è
    /// ancora in corso (§11bis, regola 4): il database non lo impedisce.
    /// </summary>
    public const string Archived = "archived";
}

/// <summary>La categoria di un tour, per la vetrina pubblica.</summary>
public sealed class TourCategory
{
    public int Id { get; init; }
    public required int DivisionId { get; init; }
    public required string Name { get; set; }
    public required string Slug { get; set; }
    public int SortOrder { get; set; }
    public string? Color { get; set; }
}
