using System.Text.RegularExpressions;

namespace TourSystem.Application.Authorization;

/// <summary>Esito della mappatura: cosa si ha, cosa si potrebbe ricevere, e da dove viene.</summary>
/// <param name="Granted">Ruoli derivati dalle cariche, da scrivere con <c>source='staff_position'</c>.</param>
/// <param name="EligibleForManualGrant">Ruoli che a questa persona si possono assegnare a mano.</param>
/// <param name="GrantedBy">
/// Per ogni ruolo, la carica che l'ha prodotto. Finisce in <c>user_role.source_ref</c>,
/// che è <c>VARCHAR(32)</c>: ci sta un codice solo, non l'elenco — ed è giusto così,
/// perché la domanda a cui deve rispondere è «perché costui è tour manager?».
/// </param>
public sealed record RoleDerivation(
    IReadOnlySet<string> Granted,
    IReadOnlySet<string> EligibleForManualGrant,
    IReadOnlyDictionary<string, string> GrantedBy);

/// <summary>
/// Traduce le cariche IVAO in ruoli locali (ADR-006). Funzione pura: nessun
/// database, nessuna rete — è la parte che si può provare senza fare login.
/// </summary>
public static class StaffPositionRoleMapper
{
    /// <summary>
    /// Le regexp arrivano dalla configurazione, quindi possono essere scritte
    /// male: un timeout breve evita che una riga sbagliata blocchi un login.
    /// </summary>
    private static readonly TimeSpan PatternTimeout = TimeSpan.FromMilliseconds(100);

    /// <summary>
    /// Il claim <c>ivao.aero/staff_positions</c> è una stringa sola con le
    /// cariche separate da spazio — <c>"IT-AOA1 IT-T03"</c>. Verificato sul
    /// campo il 28/08/2026, non dedotto dalla documentazione.
    /// </summary>
    public static IReadOnlyList<string> ParsePositions(string? claimValue) =>
        string.IsNullOrWhiteSpace(claimValue)
            ? []
            : claimValue.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries
                                              | StringSplitOptions.TrimEntries);

    public static RoleDerivation Derive(
        IEnumerable<string> positions,
        IEnumerable<RoleMappingRule> rules)
    {
        ArgumentNullException.ThrowIfNull(positions);
        ArgumentNullException.ThrowIfNull(rules);

        var held = positions.ToArray();
        var granted = new HashSet<string>(StringComparer.Ordinal);
        var eligible = new HashSet<string>(StringComparer.Ordinal);
        var grantedBy = new Dictionary<string, string>(StringComparer.Ordinal);

        foreach (var rule in rules)
        {
            if (string.IsNullOrWhiteSpace(rule.Role))
            {
                continue;
            }

            var exact = rule.Match.Count == 0
                ? null
                : Array.Find(held, p => rule.Match.Contains(p, StringComparer.OrdinalIgnoreCase));
            if (exact is not null)
            {
                granted.Add(rule.Role);
                grantedBy.TryAdd(rule.Role, exact);
            }

            var byPattern = FirstMatch(rule.MatchPattern, held);
            if (byPattern is not null)
            {
                granted.Add(rule.Role);
                grantedBy.TryAdd(rule.Role, byPattern);
            }

            if (FirstMatch(rule.EligibleForManualGrant, held) is not null)
            {
                eligible.Add(rule.Role);
            }
        }

        // Chi ha già il ruolo non ha bisogno che glielo si possa dare a mano.
        eligible.ExceptWith(granted);

        return new RoleDerivation(granted, eligible, grantedBy);
    }

    /// <returns>La prima carica che soddisfa il criterio, o <c>null</c>.</returns>
    private static string? FirstMatch(string? pattern, string[] positions)
    {
        if (string.IsNullOrWhiteSpace(pattern))
        {
            return null;
        }

        var regex = new Regex(
            pattern,
            RegexOptions.CultureInvariant | RegexOptions.IgnoreCase,
            PatternTimeout);

        return Array.Find(positions, regex.IsMatch);
    }
}
