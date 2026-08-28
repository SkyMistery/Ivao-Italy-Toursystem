using System.Globalization;
using Microsoft.AspNetCore.Localization;
using TourSystem.Application.Authorization;
using TourSystem.Application.Localization;

namespace TourSystem.Web.Localization;

public static class LocalizationExtensions
{
    /// <summary>Il cookie standard di ASP.NET per la lingua scelta.</summary>
    public static readonly string CultureCookieName = CookieRequestCultureProvider.DefaultCookieName;

    /// <summary>Il claim in cui il login mette la lingua registrata sul pilota.</summary>
    public const string LanguageClaim = "preferred_lang";

    public static IServiceCollection AddTourSystemLocalization(
        this IServiceCollection services,
        DivisionOptions division)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(division);

        services.AddLocalization(options => options.ResourcesPath = "Resources");

        var languages = SupportedLanguages.Normalise(division.Languages);
        var cultures = languages.Select(CultureInfo.GetCultureInfo).ToList();

        services.Configure<RequestLocalizationOptions>(options =>
        {
            // L'inglese è il default e non è disattivabile (§9.6): è il primo
            // della lista normalizzata, e ci arriva chiunque non abbia detto altro.
            options.DefaultRequestCulture = new RequestCulture(SupportedLanguages.Fallback);
            options.SupportedCultures = cultures;
            options.SupportedUICultures = cultures;
            options.ApplyCurrentCultureToResponseHeaders = true;

            // L'ordine è la regola di §9.6, dal più esplicito al più generico:
            //   1. la scelta fatta ora, che sta nel cookie;
            //   2. la lingua registrata sul pilota, che il login mette nel claim
            //      — così la scelta lo segue su un altro computer;
            //   3. quello che chiede il browser;
            //   4. l'inglese.
            options.RequestCultureProviders =
            [
                new CookieRequestCultureProvider(),
                new ClaimCultureProvider(languages),
                new AcceptLanguageHeaderRequestCultureProvider(),
            ];
        });

        return services;
    }
}

/// <summary>
/// Legge la lingua dal claim messo al login. Non tocca il database: la
/// preferenza viaggia nel cookie di autenticazione, e una query per richiesta
/// solo per sapere in che lingua scrivere sarebbe un prezzo assurdo.
/// </summary>
internal sealed class ClaimCultureProvider(IReadOnlyList<string> supported) : RequestCultureProvider
{
    public override Task<ProviderCultureResult?> DetermineProviderCultureResult(HttpContext httpContext)
    {
        ArgumentNullException.ThrowIfNull(httpContext);

        var claim = httpContext.User.FindFirst(LocalizationExtensions.LanguageClaim)?.Value;
        if (string.IsNullOrWhiteSpace(claim))
        {
            return Task.FromResult<ProviderCultureResult?>(null);
        }

        var language = SupportedLanguages.Resolve(claim, supported);
        return Task.FromResult<ProviderCultureResult?>(new ProviderCultureResult(language));
    }
}
