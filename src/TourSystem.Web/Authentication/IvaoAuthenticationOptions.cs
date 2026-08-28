using System.ComponentModel.DataAnnotations;

namespace TourSystem.Web.Authentication;

/// <summary>
/// Configurazione del login IVAO. Client id e segreto NON stanno qui: arrivano
/// da user-secrets in sviluppo e dalle variabili d'ambiente sul Plesk.
/// </summary>
public sealed class IvaoAuthenticationOptions
{
    public const string SectionName = "Ivao";

    /// <summary>
    /// L'issuer OIDC. Il discovery sta su
    /// <c>{Authority}/.well-known/openid-configuration</c>; l'authorization
    /// endpoint che ne esce vive su un host diverso (<c>sso.ivao.aero</c>), ed è
    /// normale.
    /// </summary>
    [Required]
    public string Authority { get; set; } = "https://api.ivao.aero";

    [Required]
    public string ClientId { get; set; } = string.Empty;

    [Required]
    public string ClientSecret { get; set; } = string.Empty;

    /// <summary>Deve combaciare con il redirect URI registrato presso IVAO.</summary>
    public string CallbackPath { get; set; } = "/signin-oidc";

    public string SignedOutCallbackPath { get; set; } = "/signout-callback-oidc";

    /// <summary>
    /// Scope richiesti. L'issuer ne dichiara venti; qui si chiede il minimo che
    /// serve a sapere chi è l'utente — il resto si aggiunge quando serve davvero.
    /// </summary>
    public IList<string> Scopes { get; init; } = ["openid", "profile", "email"];

    /// <summary>
    /// Validazione del nonce OIDC. Spenta di default perché l'issuer IVAO non lo
    /// trasporta: il codice di autorizzazione è un JWT autoconsistente che porta
    /// <c>sub</c>, <c>aud</c>, <c>scope</c>, <c>redirectUrl</c> e <c>pkce</c>, e
    /// nessun nonce (ADR-046). Resta un interruttore perché il giorno in cui IVAO
    /// lo trasportasse, riaccenderlo è una riga di configurazione.
    /// </summary>
    public bool RequireNonce { get; set; }
}
