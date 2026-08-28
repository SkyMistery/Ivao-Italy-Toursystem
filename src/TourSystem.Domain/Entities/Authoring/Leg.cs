namespace TourSystem.Domain.Entities.Authoring;

/// <summary>Un gruppo di leg che si suppone il pilota voli in una giornata.</summary>
public sealed class Rotation
{
    public int Id { get; init; }
    public required int TourId { get; init; }
    public required int Seq { get; init; }
    public string? Name { get; set; }
    public string? DescriptionI18nJson { get; set; }
}

/// <summary>
/// Una leg: la tratta che il pilota vola e riporta. È l'unità di tutto — il
/// PIREP, il progresso, i punti — e il <b>form di modifica della singola leg</b>
/// è il banco di prova dell'interfaccia (§9.7.2).
/// </summary>
public sealed class Leg
{
    public int Id { get; init; }
    public required int TourId { get; init; }

    /// <summary>
    /// Ridondante rispetto al tour, ma serve alla chiave esterna composita che
    /// impedisce a una leg di appartenere a un contenitore.
    /// </summary>
    public string TourKind { get; set; } = TourKinds.Standalone;

    public int? RotationId { get; set; }

    /// <summary>Progressivo dentro il tour, senza buchi.</summary>
    public required int LegNo { get; set; }

    public int? SeqInRotation { get; set; }
    public string? Title { get; set; }

    public required string DepIcao { get; set; }
    public required string ArrIcao { get; set; }

    /// <summary>Rotta obbligatoria come stringa di piano di volo. NULL = libera.</summary>
    public string? PrescribedRoute { get; set; }

    /// <summary>
    /// Distanza ortodromica fra i due aeroporti, <b>calcolata</b>: non la scrive
    /// il tour manager. È questa che conta per il completamento a distanza
    /// (ADR-043).
    /// ⚠️ Un tour a miglia la pretende su tutte le leg (§11bis, regola 5).
    /// </summary>
    public decimal? DistanceNm { get; set; }

    public DateTime? WindowFrom { get; set; }
    public DateTime? WindowTo { get; set; }

    public int? EventId { get; set; }
    public int? RulesetId { get; set; }

    public int Points { get; set; }
    public string? Notes { get; set; }

    /// <summary>
    /// <c>false</c> = ritirata: non più volabile, ma i PIREP già fatti restano.
    /// Dopo la pubblicazione una leg non si cancella (§5.2).
    /// </summary>
    public bool IsActive { get; set; } = true;

    public int RowVersion { get; set; }
}

/// <summary>Vincolo di aeromobile su una leg: per tipo, famiglia o categoria di turbolenza.</summary>
public sealed class LegAircraft
{
    public required int LegId { get; init; }

    /// <summary><c>type</c> · <c>family</c> · <c>wtc</c>.</summary>
    public required string Kind { get; init; }

    public required string Value { get; init; }

    /// <summary><c>allow</c> · <c>deny</c>.</summary>
    public required string Mode { get; init; }
}

/// <summary>Vincolo di callsign su una singola leg.</summary>
public sealed class LegCallsignRule
{
    public required int LegId { get; init; }
    public required string Pattern { get; init; }
    public required string Mode { get; init; }
}

/// <summary>
/// Una regola personalizzata di leg (§7.1.3). Non è codice: è un
/// <b>template parametrico</b> scelto da un catalogo, così il tour manager
/// scrive regole senza che nessuno scriva codice.
/// </summary>
public sealed class LegRule
{
    public int Id { get; init; }
    public required int LegId { get; init; }

    /// <summary>Il template del catalogo, es. <c>min_flight_time</c>.</summary>
    public required string Template { get; init; }

    public required string ParamsJson { get; set; }

    /// <summary><c>info</c> · <c>warning</c> · <c>fail</c>.</summary>
    public required string Severity { get; set; }

    /// <summary>
    /// Che ne è di questa regola se la leg viene volata in più tratte (ADR-042):
    /// <c>carry</c> si applica sull'unione, <c>waive</c> non si valuta,
    /// <c>soften</c> si valuta ma l'esito peggiore è un avviso.
    /// </summary>
    public string OnDiversion { get; set; } = "soften";

    /// <summary>Il motivo che il pilota vedrà. Obbligatorio (ADR-008).</summary>
    public required string ReasonCode { get; set; }

    public string? TextI18nJson { get; set; }
}

/// <summary>
/// Una manovra obbligatoria su una leg (§7.1.4). Sono <b>ordinate</b>: «tocca e
/// riparti a Courchevel, poi atterra a Chambéry» non è la stessa cosa al
/// contrario.
/// </summary>
public sealed class LegManoeuvre
{
    public int Id { get; init; }
    public required int LegId { get; init; }
    public required int Seq { get; init; }

    /// <summary><see cref="ManoeuvreTypes"/>: l'elenco è chiuso, lo impone il database.</summary>
    public required string Type { get; init; }

    public string? AirportIcao { get; set; }
    public string? Runway { get; set; }

    /// <summary>ILS, RNAV, VOR… <b>Dichiarato</b> dal pilota, non verificabile dalla traccia.</summary>
    public string? ApproachKind { get; set; }

    public int Count { get; set; } = 1;
    public string Severity { get; set; } = "warning";
}

/// <summary>I valori che <c>ck_lm_type</c> ammette.</summary>
public static class ManoeuvreTypes
{
    public const string Approach = "approach";
    public const string GoAround = "go_around";

    /// <summary>
    /// Con un campionamento del tracker di ~10 s lascia 1-2 punti: non può mai
    /// essere l'unico motivo di un rigetto (VERIFICHE E2).
    /// </summary>
    public const string TouchAndGo = "touch_and_go";

    public const string FullStop = "full_stop";
    public const string LowPass = "low_pass";
    public const string Circuit = "circuit";
}
