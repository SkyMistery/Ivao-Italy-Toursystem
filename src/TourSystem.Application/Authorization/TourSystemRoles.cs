namespace TourSystem.Application.Authorization;

/// <summary>
/// I ruoli di ARCHITETTURA §4. Sono stringhe perché lo schema li conserva come
/// stringhe (<c>user_role.role</c>, VARCHAR(32)): un enum qui e un VARCHAR là si
/// disallineano appena qualcuno aggiunge un valore da una parte sola.
/// </summary>
public static class TourSystemRoles
{
    public const string Pilot = "pilot";
    public const string Controller = "controller";
    public const string Validator = "validator";
    public const string TourManager = "tour_manager";
    public const string AwardOfficer = "award_officer";
    public const string DivisionAdmin = "division_admin";
    public const string Agent = "agent";

    /// <summary>
    /// «Division Admin implica tutti i ruoli subordinati» (§4.1). L'implicazione
    /// si applica quando si costruiscono i claim, <b>non</b> si materializza in
    /// righe di <c>user_role</c>: quattro righe al posto di una renderebbero
    /// illeggibile da dove viene davvero un permesso, e andrebbero riscritte
    /// tutte il giorno che la gerarchia cambia.
    /// </summary>
    private static readonly Dictionary<string, string[]> Implied = new(StringComparer.Ordinal)
    {
        [DivisionAdmin] = [TourManager, AwardOfficer, Validator],
        [TourManager] = [Validator],
    };

    /// <summary>Espande i ruoli assegnati con quelli che ne discendono.</summary>
    public static IReadOnlySet<string> Expand(IEnumerable<string> granted)
    {
        ArgumentNullException.ThrowIfNull(granted);

        var result = new HashSet<string>(StringComparer.Ordinal);
        foreach (var role in granted)
        {
            result.Add(role);
            if (Implied.TryGetValue(role, out var implied))
            {
                result.UnionWith(implied);
            }
        }

        return result;
    }
}
