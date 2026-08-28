using System.Globalization;

namespace TourSystem.Application.Localization;

/// <summary>
/// Le lingue dell'interfaccia. «L'inglese è obbligatorio e non disattivabile»
/// (§9.6): non è un default che si può cambiare, è un invariante — ed è per
/// questo che sta in una funzione e non in un file di configurazione, dove
/// qualcuno prima o poi lo toglierebbe.
/// </summary>
public static class SupportedLanguages
{
    /// <summary>La lingua franca di IVAO, e il fallback di ogni contenuto.</summary>
    public const string Fallback = "en";

    /// <summary>
    /// Normalizza l'elenco dichiarato dalla divisione: l'inglese c'è sempre ed è
    /// il primo, i doppioni spariscono, e ciò che non è una cultura valida viene
    /// scartato invece di far fallire l'avvio.
    /// </summary>
    public static IReadOnlyList<string> Normalise(IEnumerable<string>? configured)
    {
        var result = new List<string> { Fallback };

        foreach (var candidate in configured ?? [])
        {
            var tag = candidate?.Trim();
            if (string.IsNullOrEmpty(tag) || !IsKnownCulture(tag))
            {
                continue;
            }

            if (!result.Contains(tag, StringComparer.OrdinalIgnoreCase))
            {
                result.Add(tag);
            }
        }

        return result;
    }

    /// <summary>
    /// La lingua da usare per una persona, fra quelle attive. Serve anche fuori
    /// da una richiesta HTTP — le mail di feedback si scrivono in un job, e
    /// vanno nella lingua scelta dal pilota, non in quella del validatore (§9.6).
    /// </summary>
    public static string Resolve(string? preferred, IReadOnlyList<string> supported)
    {
        ArgumentNullException.ThrowIfNull(supported);

        if (string.IsNullOrWhiteSpace(preferred))
        {
            return Fallback;
        }

        var tag = preferred.Trim();

        var exact = supported.FirstOrDefault(l => string.Equals(l, tag, StringComparison.OrdinalIgnoreCase));
        if (exact is not null)
        {
            return exact;
        }

        // 'it-IT' vale come 'it' se la divisione ha attivato l'italiano: il
        // browser manda la forma lunga, la configurazione di solito la corta.
        var dash = tag.IndexOf('-', StringComparison.Ordinal);
        if (dash > 0)
        {
            var neutral = tag[..dash];
            var match = supported.FirstOrDefault(l => string.Equals(l, neutral, StringComparison.OrdinalIgnoreCase));
            if (match is not null)
            {
                return match;
            }
        }

        return Fallback;
    }

    private static bool IsKnownCulture(string tag)
    {
        try
        {
            // Le culture inventate non devono arrivare al middleware: lì
            // diventerebbero un'eccezione all'avvio invece di una riga ignorata.
            CultureInfo.GetCultureInfo(tag);
            return true;
        }
        catch (CultureNotFoundException)
        {
            return false;
        }
    }
}
