using System.Security.Claims;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;

namespace TourSystem.Web.Authentication;

public static class IvaoAuthenticationExtensions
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
                options.UsePkce = true;                       // S256: l'issuer lo dichiara
                options.SaveTokens = true;
                options.GetClaimsFromUserInfoEndpoint = true;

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
            });

        services.AddAuthorization();
        services.AddCascadingAuthenticationState();

        return services;
    }
}
