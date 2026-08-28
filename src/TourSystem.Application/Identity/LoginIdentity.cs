namespace TourSystem.Application.Identity;

/// <summary>
/// Quello che il login IVAO ci consegna, già ripulito dai claim. Tutto ciò che
/// sta qui viene dall'id_token: nessuna chiamata all'API è necessaria.
/// </summary>
/// <param name="Vid">Il claim <c>sub</c>. È la chiave dell'utente, non ne generiamo una nostra.</param>
/// <param name="DivisionCode">Il claim <c>ivao.aero/division</c>, es. <c>IT</c>.</param>
/// <param name="StaffPositions">Le cariche del claim <c>ivao.aero/staff_positions</c>.</param>
public sealed record LoginIdentity(
    int Vid,
    string? FirstName,
    string? LastName,
    string? Email,
    string? DivisionCode,
    IReadOnlyList<string> StaffPositions);

/// <summary>Com'è messo l'utente dopo che il login lo ha allineato.</summary>
/// <param name="Roles">I ruoli attivi, già espansi con quelli impliciti.</param>
/// <param name="PreferredLanguage">
/// La lingua registrata sul pilota, risolta fra quelle attive nella divisione.
/// Il login la mette in un claim, così l'interfaccia la usa senza interrogare
/// il database a ogni richiesta.
/// </param>
public sealed record ProvisionedUser(IReadOnlySet<string> Roles, string PreferredLanguage);

/// <summary>
/// Allinea utente, cariche e ruoli a ogni accesso (§4.1). Il contratto sta qui
/// perché è un caso d'uso; l'implementazione parla con il database e sta in
/// Infrastructure.
/// </summary>
public interface ILoginProvisioner
{
    Task<ProvisionedUser> ProvisionAsync(LoginIdentity identity, CancellationToken cancellationToken);
}

/// <summary>
/// Le preferenze che il pilota cambia da sé. La lingua va conservata, non solo
/// tenuta in un cookie: le mail di feedback si scrivono in un job, fuori da
/// qualunque richiesta, e vanno nella lingua scelta dal pilota (§9.6).
/// </summary>
public interface IUserPreferences
{
    Task SetLanguageAsync(int vid, string language, CancellationToken cancellationToken);
}
