using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using TourSystem.Application.Auditing;
using TourSystem.Application.Authorization;
using TourSystem.Infrastructure;
using TourSystem.Web.Authentication;
using TourSystem.Web.Components;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

var division = builder.Configuration.GetSection(DivisionOptions.SectionName)
    .Get<DivisionOptions>() ?? new DivisionOptions();

// Registrato PRIMA della persistenza: quella usa TryAdd per l'attore di
// sistema, quindi chi arriva prima vince e qui vogliamo quello vero.
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ICurrentActorAccessor, HttpContextActorAccessor>();

builder.Services.AddTourSystemPersistence(
    builder.Configuration.GetConnectionString("TourSystem")
        ?? throw new InvalidOperationException(
            "Manca la stringa di connessione 'TourSystem'. In sviluppo sta in " +
            "appsettings.Development.json, in produzione nelle variabili d'ambiente."),
    division);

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

app.UseAntiforgery();

// Il login manda a IVAO; il ritorno atterra su returnUrl, che accettiamo solo
// se è un percorso di questo sito: un redirect aperto è un regalo a chi vuole
// far atterrare un utente autenticato altrove.
app.MapGet("/login", (HttpContext http, string? returnUrl) =>
    Results.Challenge(
        new AuthenticationProperties { RedirectUri = LocalPathOr(returnUrl, "/") },
        [IvaoAuthenticationExtensions.Scheme]));

app.MapPost("/logout", (HttpContext http) =>
    Results.SignOut(
        new AuthenticationProperties { RedirectUri = "/" },
        [CookieAuthenticationDefaults.AuthenticationScheme, IvaoAuthenticationExtensions.Scheme]));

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
