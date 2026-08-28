using System.Text.RegularExpressions;

namespace TourSystem.Application.Authorization;

/// <summary>Esito della mappatura: cosa si ha, e cosa si potrebbe ricevere.</summary>
/// <param name="Granted">Ruoli derivati dalle cariche, da scrivere con <c>source='staff_position'</c>.</param>
/// <param name="EligibleForManualGrant">Ruoli che a questa persona si possono assegnare a mano.</param>
public sealed record RoleDerivation(
    IReadOnlySet<string> Granted,
    IReadOnlySet<string> EligibleForManualGrant);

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

        foreach (var rule in rules)
        {
            if (string.IsNullOrWhiteSpace(rule.Role))
            {
                continue;
            }

            if (rule.Match.Count > 0
                && held.Any(p => rule.Match.Contains(p, StringComparer.OrdinalIgnoreCase)))
            {
                granted.Add(rule.Role);
            }

            if (Matches(rule.MatchPattern, held))
            {
                granted.Add(rule.Role);
            }

            if (Matches(rule.EligibleForManualGrant, held))
            {
                eligible.Add(rule.Role);
            }
        }

        // Chi ha già il ruolo non ha bisogno che glielo si possa dare a mano.
        eligible.ExceptWith(granted);

        return new RoleDerivation(granted, eligible);
    }

    private static bool Matches(string? pattern, string[] positions)
    {
        if (string.IsNullOrWhiteSpace(pattern))
        {
            return false;
        }

        var regex = new Regex(
            pattern,
            RegexOptions.CultureInvariant | RegexOptions.IgnoreCase,
            PatternTimeout);

        return positions.Any(regex.IsMatch);
    }
}
