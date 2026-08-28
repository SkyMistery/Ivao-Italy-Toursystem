using Microsoft.IdentityModel.Protocols.OpenIdConnect;

namespace TourSystem.Web.Authentication;

/// <summary>
/// Validatore di protocollo che non guarda il nonce, e basta: tutto il resto
/// — <c>c_hash</c>, <c>at_hash</c>, la coerenza della risposta — resta validato
/// dall'implementazione standard.
/// <para>
/// Serve perché <c>RequireNonce = false</c> non è sufficiente: il validatore
/// standard solleva <c>IDX21323</c> anche a nonce spento, quando l'id_token ne
/// porta uno e il client non ne ha uno atteso. E l'id_token di IVAO porta
/// <b>sempre</b> un nonce, anche quando la richiesta di autorizzazione non ne
/// contiene alcuno — verificato sul campo il 28/08/2026. Vedi ADR-046.
/// </para>
/// </summary>
internal sealed class NonceAgnosticProtocolValidator : OpenIdConnectProtocolValidator
{
    public NonceAgnosticProtocolValidator()
    {
        // Gli stessi valori che OpenIdConnectOptions applica al validatore che
        // costruisce da sé. Vanno ripetuti qui perché sostituire l'oggetto
        // significa perdere la sua configurazione: lo state, in particolare, lo
        // valida il handler con il cookie di correlazione, non il validatore —
        // lasciarlo a 'true' fa fallire ogni login con IDX21329.
        RequireStateValidation = false;
        NonceLifetime = TimeSpan.FromMinutes(15);
        RequireNonce = false;
    }

    protected override void ValidateNonce(OpenIdConnectProtocolValidationContext validationContext)
    {
        // Volutamente vuoto: il legame fra richiesta e risposta lo garantiscono
        // PKCE (S256) e la correlazione su state, non il nonce.
    }
}
