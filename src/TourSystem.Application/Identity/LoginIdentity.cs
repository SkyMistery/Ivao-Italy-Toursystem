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

/// <summary>
/// Allinea utente, cariche e ruoli a ogni accesso (§4.1). Il contratto sta qui
/// perché è un caso d'uso; l'implementazione parla con il database e sta in
/// Infrastructure.
/// </summary>
public interface ILoginProvisioner
{
    /// <returns>I ruoli attivi, già espansi con quelli impliciti.</returns>
    Task<IReadOnlySet<string>> ProvisionAsync(LoginIdentity identity, CancellationToken cancellationToken);
}
