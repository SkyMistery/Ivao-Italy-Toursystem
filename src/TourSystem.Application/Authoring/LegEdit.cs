using System.ComponentModel.DataAnnotations;

namespace TourSystem.Application.Authoring;

/// <summary>
/// La leg come si modifica a mano, una alla volta. È il modello del form, e le
/// annotazioni sono la validazione lato client: quello che si può dire subito,
/// si dice subito, senza far fare un giro al server.
/// <para>
/// Distanza e durata non ci sono: la prima la ricalcola il sistema quando
/// cambiano gli aeroporti, la seconda dipende dall'aeromobile (ADR-050).
/// </para>
/// </summary>
public sealed class LegEditModel
{
    public int Id { get; set; }
    public string TourSlug { get; set; } = string.Empty;
    public string TourStatus { get; set; } = string.Empty;
    public int LegNo { get; set; }

    /// <summary>Serve solo a far fallire il salvataggio se qualcun altro è arrivato prima.</summary>
    public int RowVersion { get; set; }

    [MaxLength(160)]
    public string? Title { get; set; }

    [Required(ErrorMessage = "L'aeroporto di partenza è obbligatorio.")]
    [RegularExpression("^[A-Za-z]{4}$", ErrorMessage = "Un ICAO è di quattro lettere.")]
    public string DepIcao { get; set; } = string.Empty;

    [Required(ErrorMessage = "L'aeroporto di arrivo è obbligatorio.")]
    [RegularExpression("^[A-Za-z]{4}$", ErrorMessage = "Un ICAO è di quattro lettere.")]
    public string ArrIcao { get; set; } = string.Empty;

    [MaxLength(2000)]
    public string? PrescribedRoute { get; set; }

    public DateTime? WindowFrom { get; set; }
    public DateTime? WindowTo { get; set; }

    [Range(0, 10_000, ErrorMessage = "I punti stanno fra 0 e 10.000.")]
    public int Points { get; set; }

    [MaxLength(2000)]
    public string? Notes { get; set; }

    /// <summary>Falso = ritirata: non più volabile, ma i PIREP restano (§5.2).</summary>
    public bool IsActive { get; set; } = true;

    /// <summary>La distanza calcolata, da mostrare: non si scrive.</summary>
    public decimal? DistanceNm { get; set; }

    /// <summary>Vero se il tour è oltre la bozza: da lì serve un motivo, sempre.</summary>
    public bool RequiresReason =>
        TourStatus is not ("draft" or "review");

    /// <summary>Vero se qualcuno l'ha già volata: cambiarla è una cosa seria.</summary>
    public bool AlreadyFlown { get; set; }
}

/// <summary>Come è andato un salvataggio.</summary>
public enum LegSaveStatus
{
    Saved,

    /// <summary>Qualcun altro l'ha modificata nel frattempo. Non si sovrascrive.</summary>
    Conflict,

    /// <summary>Il modello non va bene, e il perché è nei problemi.</summary>
    Invalid,

    /// <summary>La leg non c'è più.</summary>
    Gone,
}

public sealed record LegSaveResult(LegSaveStatus Status, IReadOnlyList<string> Problems)
{
    public static readonly LegSaveResult Saved = new(LegSaveStatus.Saved, []);
    public static LegSaveResult Invalid(params string[] problems) => new(LegSaveStatus.Invalid, problems);
}
