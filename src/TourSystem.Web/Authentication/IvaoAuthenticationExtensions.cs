using System.Globalization;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Localization;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using TourSystem.Application.Authorization;
using TourSystem.Application.Identity;
using TourSystem.Web.Localization;

namespace TourSystem.Web.Authentication;

public static partial class IvaoAuthenticationExtensions
{
    public const string Scheme = "ivao";

    /// <summary>
    /// Login IVAO: authorization code + PKCE, con la sessione tenuta in un
    /// cookie. I ruoli NON arrivano da qui — si derivano dalle cariche lette
    /// dall'API IVAO (ADR-006), e quello è un passo successivo.
    /// </summary>
    public static IServiceCollection AddIvaoAuthentication(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        services.AddOptions<IvaoAuthenticationOptions>()
            .Bind(configuration.GetSection(IvaoAuthenticationOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        var ivao = configuration.GetSection(IvaoAuthenticationOptions.SectionName)
            .Get<IvaoAuthenticationOptions>() ?? new IvaoAuthenticationOptions();

        services.AddAuthentication(options =>
            {
                options.DefaultScheme = CookieAuthenticationDefaults.AuthenticationScheme;
                options.DefaultChallengeScheme = Scheme;
            })
            .AddCookie(CookieAuthenticationDefaults.AuthenticationScheme, options =>
            {
                options.Cookie.Name = "toursystem.auth";
                options.Cookie.HttpOnly = true;
                options.Cookie.SameSite = SameSiteMode.Lax;   // serve al ritorno dal redirect
                options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
                options.ExpireTimeSpan = TimeSpan.FromHours(8);
                options.SlidingExpiration = true;
                options.LoginPath = "/login";
                options.LogoutPath = "/logout";
            })
            .AddOpenIdConnect(Scheme, options =>
            {
                options.Authority = ivao.Authority;
                options.ClientId = ivao.ClientId;
                options.ClientSecret = ivao.ClientSecret;
                options.CallbackPath = ivao.CallbackPath;
                options.SignedOutCallbackPath = ivao.SignedOutCallbackPath;

                options.ResponseType = OpenIdConnectResponseType.Code;

                // L'issuer risponde comunque in query, qualunque cosa gli si chieda:
                // tanto vale dichiararlo, invece di chiedere form_post e ricevere altro.
                options.ResponseMode = OpenIdConnectResponseMode.Query;

                // PKCE è l'unica prova che lega la richiesta alla risposta, visto che
                // il nonce non sopravvive al giro (ADR-046). Deve restare acceso.
                options.UsePkce = true;                       // S256: l'issuer lo dichiara

                // A nonce spento non basta il flag: il validatore standard rifiuta
                // lo stesso un id_token che porti un nonce inatteso, e quello di
                // IVAO ne porta sempre uno. Vedi NonceAgnosticProtocolValidator.
                if (!ivao.RequireNonce)
                {
                    options.ProtocolValidator = new NonceAgnosticProtocolValidator();
                }

                options.SaveTokens = true;

                // Spento di proposito. L'id_token porta già tutto ciò che serve —
                // sub, email, nome, ivao.aero/staff_positions, ivao.aero/division —
                // quindi la chiamata a /v2/users/me sarebbe un giro di rete in più a
                // ogni login. E costerebbe caro: la validazione standard della
                // risposta userinfo pretende un claim 'sub' che combaci con quello
                // dell'id_token, e /v2/users/me è una risorsa REST, non un userinfo
                // OIDC. Si riaccende solo se servirà un dato che il token non porta.
                options.GetClaimsFromUserInfoEndpoint = false;

                // I claim arrivano con i nomi OIDC, non tradotti nei nomi lunghi
                // di WS-Federation: 'sub' resta 'sub'.
                options.MapInboundClaims = false;
                options.TokenValidationParameters.NameClaimType = "sub";
                options.TokenValidationParameters.RoleClaimType = ClaimTypes.Role;

                options.Scope.Clear();
                foreach (var scope in ivao.Scopes)
                {
                    options.Scope.Add(scope);
                }

                options.Events.OnTokenValidated = async context =>
                {
                    var principal = context.Principal
                        ?? throw new InvalidOperationException("Token validato senza principal.");

                    if (!int.TryParse(
                            principal.FindFirstValue(IvaoClaimTypes.Subject),
                            NumberStyles.None,
                            CultureInfo.InvariantCulture,
                            out var vid))
                    {
                        // Senza VID non c'è identità: meglio un login fallito con un
                        // motivo che un utente senza chiave in mezzo al sistema.
                        context.Fail("L'id_token IVAO non contiene un VID numerico nel claim 'sub'.");
                        return;
                    }

                    var identity = new LoginIdentity(
                        vid,
                        principal.FindFirstValue(IvaoClaimTypes.GivenName),
                        principal.FindFirstValue(IvaoClaimTypes.FamilyName),
                        principal.FindFirstValue(IvaoClaimTypes.Email),
                        principal.FindFirstValue(IvaoClaimTypes.Division),
                        StaffPositionRoleMapper.ParsePositions(
                            principal.FindFirstValue(IvaoClaimTypes.StaffPositions)));

                    var provisioner = context.HttpContext.RequestServices
                        .GetRequiredService<ILoginProvisioner>();

                    var provisioned = await provisioner
                        .ProvisionAsync(identity, context.HttpContext.RequestAborted)
                        .ConfigureAwait(false);

                    var roles = provisioned.Roles;

                    if (principal.Identity is ClaimsIdentity claimsIdentity)
                    {
                        claimsIdentity.AddClaims(
                            roles.Select(r => new Claim(ClaimTypes.Role, r)));

                        claimsIdentity.AddClaim(new Claim(
                            LocalizationExtensions.LanguageClaim, provisioned.PreferredLanguage));
                    }

                    // La lingua registrata sul pilota lo segue su un altro
                    // computer — ma non sovrascrive una scelta appena fatta su
                    // questo: chi stava leggendo in italiano non deve ritrovarsi
                    // in inglese per il solo fatto di essere entrato.
                    if (!context.HttpContext.Request.Cookies
                            .ContainsKey(LocalizationExtensions.CultureCookieName))
                    {
                        context.HttpContext.Response.Cookies.Append(
                            LocalizationExtensions.CultureCookieName,
                            CookieRequestCultureProvider.MakeCookieValue(
                                new RequestCulture(provisioned.PreferredLanguage)),
                            new CookieOptions
                            {
                                HttpOnly = false,
                                IsEssential = true,
                                SameSite = SameSiteMode.Lax,
                                Secure = true,
                                Expires = DateTimeOffset.UtcNow.AddYears(1),
                            });
                    }

                    var logger = context.HttpContext.RequestServices
                        .GetRequiredService<ILoggerFactory>()
                        .CreateLogger("Ivao.Login");

                    // Il VID e i ruoli sì, il resto no: nome ed email sono dati
                    // personali e nel log non ci vanno (§11).
                    if (logger.IsEnabled(LogLevel.Information))
                    {
                        var elenco = string.Join(", ", roles);
                        LogLoginSucceeded(logger, vid, identity.StaffPositions.Count, elenco);
                    }
                };
            });

        services.AddAuthorization();
        services.AddCascadingAuthenticationState();

        return services;
    }

    [LoggerMessage(
        Level = LogLevel.Information,
        Message = "Login IVAO: VID {Vid}, {PositionCount} cariche, ruoli attivi: {Roles}")]
    private static partial void LogLoginSucceeded(ILogger logger, int vid, int positionCount, string roles);
}
