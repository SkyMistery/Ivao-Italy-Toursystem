using System.Globalization;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Localization;
using TourSystem.Application.Airports;
using TourSystem.Application.Auditing;
using TourSystem.Application.Authorization;
using TourSystem.Application.Identity;
using TourSystem.Application.Localization;
using TourSystem.Infrastructure;
using TourSystem.Infrastructure.Ivao;
using TourSystem.Web.Authentication;
using TourSystem.Web.Components;
using TourSystem.Web.Localization;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

var division = builder.Configuration.GetSection(DivisionOptions.SectionName)
    .Get<DivisionOptions>() ?? new DivisionOptions();

// Registrato PRIMA della persistenza: quella usa TryAdd per l'attore di
// sistema, quindi chi arriva prima vince e qui vogliamo quello vero.
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ICurrentActorAccessor, HttpContextActorAccessor>();

var airports = builder.Configuration.GetSection(AirportsOptions.SectionName)
    .Get<AirportsOptions>() ?? new AirportsOptions();

// Stessa sezione del login: e' la stessa applicazione registrata presso IVAO,
// usata con client_credentials per il lavoro macchina (§11.1).
var ivaoApi = builder.Configuration.GetSection(IvaoApiOptions.SectionName)
    .Get<IvaoApiOptions>() ?? new IvaoApiOptions();

builder.Services.AddTourSystemPersistence(
    builder.Configuration.GetConnectionString("TourSystem")
        ?? throw new InvalidOperationException(
            "Manca la stringa di connessione 'TourSystem'. In sviluppo sta in " +
            "appsettings.Development.json, in produzione nelle variabili d'ambiente."),
    division,
    airports,
    ivaoApi);

builder.Services.AddTourSystemLocalization(division);
builder.Services.AddIvaoAuthentication(builder.Configuration);

var app = builder.Build();

await app.Services.EnsureDivisionAsync();
await app.Services.EnsureBootstrapAdminsAsync();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    app.UseHsts();
}
app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
app.UseHttpsRedirection();

app.UseAuthentication();
app.UseAuthorization();

// Dopo l'autenticazione, perché uno dei provider legge la lingua dal claim che
// il login ha messo nel cookie di sessione.
app.UseRequestLocalization();

app.UseAntiforgery();

// Il login manda a IVAO; il ritorno atterra su returnUrl, che accettiamo solo
// se è un percorso di questo sito: un redirect aperto è un regalo a chi vuole
// far atterrare un utente autenticato altrove.
app.MapGet("/login", (string? returnUrl) =>
    Results.Challenge(
        new AuthenticationProperties { RedirectUri = LocalPathOr(returnUrl, "/") },
        [IvaoAuthenticationExtensions.Scheme]));

app.MapPost("/logout", async (HttpContext http, IAntiforgery antiforgery) =>
{
    await antiforgery.ValidateRequestAsync(http);

    return Results.SignOut(
        new AuthenticationProperties { RedirectUri = "/" },
        [CookieAuthenticationDefaults.AuthenticationScheme, IvaoAuthenticationExtensions.Scheme]);
});

// Cambio lingua. È POST perché cambia uno stato — e per chi ha fatto l'accesso
// lo cambia sul serio: la preferenza va nel database, perché le mail di
// feedback si scrivono in un job, fuori da qualunque richiesta (§9.6).
app.MapPost("/language", async (
    HttpContext http,
    IAntiforgery antiforgery,
    IUserPreferences preferences,
    CancellationToken cancellationToken) =>
{
    await antiforgery.ValidateRequestAsync(http);

    var form = await http.Request.ReadFormAsync(cancellationToken);
    var language = SupportedLanguages.Resolve(
        form["culture"].ToString(), SupportedLanguages.Normalise(division.Languages));

    http.Response.Cookies.Append(
        LocalizationExtensions.CultureCookieName,
        CookieRequestCultureProvider.MakeCookieValue(new RequestCulture(language)),
        new CookieOptions
        {
            HttpOnly = false,          // lo legge anche il middleware standard
            IsEssential = true,        // senza, un rifiuto dei cookie spegne la lingua
            SameSite = SameSiteMode.Lax,
            Secure = true,
            Expires = DateTimeOffset.UtcNow.AddYears(1),
        });

    if (int.TryParse(
            http.User.FindFirst(IvaoClaimTypes.Subject)?.Value,
            NumberStyles.None,
            CultureInfo.InvariantCulture,
            out var vid))
    {
        await preferences.SetLanguageAsync(vid, language, cancellationToken);
    }

    return Results.LocalRedirect(LocalPathOr(form["returnUrl"].ToString(), "/"));
});

app.MapStaticAssets();
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

app.Run();

static string LocalPathOr(string? candidate, string fallback) =>
    !string.IsNullOrEmpty(candidate)
    && Uri.IsWellFormedUriString(candidate, UriKind.Relative)
    && candidate.StartsWith('/')
    && !candidate.StartsWith("//", StringComparison.Ordinal)
        ? candidate
        : fallback;

/// <summary>Reso visibile ai test di integrazione (WebApplicationFactory).</summary>
public partial class Program;
