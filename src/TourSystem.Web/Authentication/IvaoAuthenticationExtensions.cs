using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;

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

                options.Events.OnTokenValidated = context =>
                {
                    // Serve a sapere che cosa IVAO ci dà davvero: i nomi dei claim
                    // (mai i valori, che sono dati personali) e se un nonce torni
                    // indietro pur non avendolo mandato noi — è ciò che conferma
                    // ADR-046. Da togliere quando la derivazione dei ruoli è viva.
                    var logger = context.HttpContext.RequestServices
                        .GetRequiredService<ILoggerFactory>()
                        .CreateLogger("Ivao.Login");

                    if (logger.IsEnabled(LogLevel.Information))
                    {
                        var claimTypes = string.Join(", ",
                            context.Principal?.Claims.Select(c => c.Type).Distinct() ?? []);
                        var nonceInToken = (context.SecurityToken as JwtSecurityToken)?
                            .Payload.ContainsKey("nonce") ?? false;

                        LogLoginSucceeded(logger, claimTypes, nonceInToken);
                    }

                    return Task.CompletedTask;
                };
            });

        services.AddAuthorization();
        services.AddCascadingAuthenticationState();

        return services;
    }

    [LoggerMessage(
        Level = LogLevel.Information,
        Message = "Login IVAO riuscito. Claim ricevuti: {ClaimTypes}. Nonce nell'id_token: {NonceInToken}")]
    private static partial void LogLoginSucceeded(ILogger logger, string claimTypes, bool nonceInToken);
}
