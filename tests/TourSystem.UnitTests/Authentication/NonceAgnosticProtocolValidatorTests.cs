using System.IdentityModel.Tokens.Jwt;
using System.Reflection;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using TourSystem.Web.Authentication;

namespace TourSystem.UnitTests.Authentication;

/// <summary>
/// Il validatore che non guarda il nonce (ADR-046). È una <b>validazione OIDC
/// disattivata di proposito</b>, e fino a questo test non era provata da niente:
/// un aggiornamento di <c>Microsoft.AspNetCore.Authentication.OpenIdConnect</c>
/// poteva cambiare la classe base in silenzio, e il login sarebbe tornato a
/// rompersi con lo stesso <c>IDX21323</c> di cui si è già persa mezza giornata
/// il 28/08/2026.
/// <para>
/// Le due cose che il test tiene ferme sono esattamente quelle che sono già
/// andate storte una volta: che l'override <b>serva davvero</b> (non è
/// decorazione: la classe base solleva), e che sostituire l'oggetto <b>non
/// faccia perdere i default</b> di <c>OpenIdConnectOptions</c> — il buco che ha
/// prodotto <c>IDX21329</c> su ogni login.
/// </para>
/// </summary>
public sealed class NonceAgnosticProtocolValidatorTests
{
    private const string NonceNelToken = "nonce-che-IVAO-manda-comunque";

    private static OpenIdConnectProtocolValidationContext ContestoSenzaNonceAtteso() =>
        new()
        {
            // L'id_token di IVAO porta SEMPRE un nonce, anche quando la richiesta
            // di autorizzazione non ne conteneva alcuno: verificato sul campo.
            ValidatedIdToken = new JwtSecurityToken(
                claims: [new Claim("nonce", NonceNelToken)]),
            Nonce = null,
        };

    private static void InvocaValidateNonce(
        OpenIdConnectProtocolValidator validatore, OpenIdConnectProtocolValidationContext contesto)
    {
        var metodo = typeof(OpenIdConnectProtocolValidator).GetMethod(
            "ValidateNonce", BindingFlags.Instance | BindingFlags.NonPublic)
            ?? throw new InvalidOperationException(
                "ValidateNonce non esiste più sulla classe base: l'override di "
                + "NonceAgnosticProtocolValidator non protegge più niente.");

        try
        {
            metodo.Invoke(validatore, [contesto]);
        }
        catch (TargetInvocationException ex) when (ex.InnerException is not null)
        {
            throw ex.InnerException;
        }
    }

    [Fact]
    public void IlNonceNonSiGuarda_ancheQuandoLIdTokenNePorta1()
    {
        var validatore = new NonceAgnosticProtocolValidator();

        // Non solleva: è tutto quello che deve fare.
        InvocaValidateNonce(validatore, ContestoSenzaNonceAtteso());
    }

    [Fact]
    public void SpegnereRequireNonce_nonBasta_edEIlMotivoPerCuiQuestaClasseEsiste()
    {
        // La prova che l'override porta un peso. Se un giorno la classe base
        // smettesse di sollevare qui, questo test fallirebbe — e sarebbe la
        // notizia che NonceAgnosticProtocolValidator si può togliere.
        var standard = new OpenIdConnectProtocolValidator { RequireNonce = false };

        var errore = Assert.ThrowsAny<Exception>(
            () => InvocaValidateNonce(standard, ContestoSenzaNonceAtteso()));

        Assert.Contains("IDX21323", errore.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void SostituireIlValidatore_nonFaPerdereIDefaultDiOpenIdConnectOptions()
    {
        // Il difetto vero della prima versione: si sostituisce l'oggetto e si
        // perde la sua configurazione. RequireStateValidation lasciato a 'true'
        // fa fallire OGNI login con IDX21329, perché lo state lo valida il
        // handler con il cookie di correlazione, non il validatore.
        var quelloDiCasa = new OpenIdConnectOptions().ProtocolValidator;
        var ilNostro = new NonceAgnosticProtocolValidator();

        Assert.Equal(quelloDiCasa.RequireStateValidation, ilNostro.RequireStateValidation);
        Assert.Equal(quelloDiCasa.NonceLifetime, ilNostro.NonceLifetime);

        // L'unica differenza voluta, oltre all'override.
        Assert.False(ilNostro.RequireNonce);
    }
}
