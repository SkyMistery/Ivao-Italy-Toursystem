using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using TourSystem.Application.Airports;
using TourSystem.Application.Auditing;
using TourSystem.Application.Authorization;
using TourSystem.Application.Identity;
using TourSystem.Domain.Entities;
using TourSystem.Application.Authoring;
using TourSystem.Infrastructure.Airports;
using TourSystem.Infrastructure.Authoring;
using TourSystem.Infrastructure.Auditing;
using TourSystem.Infrastructure.Identity;
using TourSystem.Infrastructure.Ivao;
using TourSystem.Infrastructure.Persistence;
using TourSystem.Infrastructure.Pireps;

namespace TourSystem.Infrastructure;

public static class InfrastructureServiceCollectionExtensions
{
    public static IServiceCollection AddTourSystemPersistence(
        this IServiceCollection services,
        string connectionString,
        DivisionOptions division,
        AirportsOptions? airports = null,
        IvaoApiOptions? ivaoApi = null)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);
        ArgumentNullException.ThrowIfNull(division);

        services.AddSingleton(division);
        services.AddSingleton(TimeProvider.System);

        // La versione è dichiarata, non rilevata: AutoDetect aprirebbe una
        // connessione all'avvio, e un database irraggiungibile diventerebbe
        // un'applicazione che non parte invece di una pagina che dice cosa manca.
        services.AddDbContext<TourSystemDbContext>(options =>
            options.UseMySql(connectionString, new MariaDbServerVersion(new Version(11, 4, 0))));

        services.AddScoped<IAuditLog, AuditLog>();
        services.AddScoped<BootstrapAdminReconciler>();
        services.AddScoped<ILoginProvisioner, LoginProvisioner>();
        services.AddScoped<IUserPreferences, UserPreferences>();

        services.AddSingleton(airports ?? new AirportsOptions());
        services.AddSingleton(ivaoApi ?? new IvaoApiOptions());

        services.AddHttpClient<IvaoApiClient>((provider, client) =>
        {
            var api = provider.GetRequiredService<IvaoApiOptions>();
            client.BaseAddress = new Uri(api.ApiBaseUrl);

            // Il catalogo e' 14 MB: il default di 100 secondi lo taglierebbe a
            // meta' su una linea lenta.
            client.Timeout = TimeSpan.FromMinutes(10);
            client.DefaultRequestHeaders.UserAgent.ParseAdd("IvaoTourSystem/0.1 (+https://tours.it.ivao.aero)");
        });

        services.AddScoped<AirportCatalogueSynchroniser>();
        services.AddScoped<SeasonDiffCalculator>();
        services.AddScoped<SeasonImporter>();
        services.AddScoped<SeasonPlanInterpreter>();
        services.AddScoped<LegEditor>();
        services.AddScoped<SeasonCloner>();
        services.AddScoped<TourPublicationChecker>();
        services.AddScoped<TourPublisher>();
        services.AddScoped<TourTextEditor>();
        services.AddScoped<ReviewDispatcher>();
        services.AddScoped<PirepDecider>();
        services.AddScoped<IAirportLookup, AirportCacheLookup>();

        services.AddHttpClient<OurAirportsComplement>(client =>
        {
            // Diciassette megabyte di CSV: il default di 100 secondi li
            // taglierebbe a meta' su una linea lenta.
            client.Timeout = TimeSpan.FromMinutes(10);
            client.DefaultRequestHeaders.UserAgent.ParseAdd("IvaoTourSystem/0.1 (+https://tours.it.ivao.aero)");
        });
        services.AddHostedService<AirportCacheHostedService>();

        // Fuori da una richiesta HTTP ad agire è il sistema. Il Web sostituisce
        // questa registrazione con una che legge l'utente e l'IP dalla richiesta.
        services.TryAddScoped<ICurrentActorAccessor, SystemActorAccessor>();

        return services;
    }

    /// <summary>
    /// Crea la riga di divisione se manca. È l'unico dato che il sistema si
    /// scrive da sé: senza, nessun ruolo è assegnabile e nessun tour ha un
    /// posto dove stare.
    /// </summary>
    public static async Task EnsureDivisionAsync(
        this IServiceProvider services, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(services);

        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<TourSystemDbContext>();
        var division = scope.ServiceProvider.GetRequiredService<DivisionOptions>();
        var clock = scope.ServiceProvider.GetRequiredService<TimeProvider>();

        if (await db.Divisions.AnyAsync(d => d.Code == division.Code, cancellationToken).ConfigureAwait(false))
        {
            return;
        }

        db.Divisions.Add(new Division
        {
            Code = division.Code,
            Name = division.Name,
            Timezone = division.Timezone,
            SettingsJson = "{}",
            CreatedAt = clock.GetUtcNow().UtcDateTime,
        });

        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Allinea i <c>division_admin</c> dichiarati in configurazione. Va chiamata
    /// dopo <see cref="EnsureDivisionAsync"/>: senza divisione non c'è nessun
    /// posto dove mettere un ruolo.
    /// </summary>
    public static async Task EnsureBootstrapAdminsAsync(
        this IServiceProvider services, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(services);

        await using var scope = services.CreateAsyncScope();
        await scope.ServiceProvider
            .GetRequiredService<BootstrapAdminReconciler>()
            .ReconcileAsync(cancellationToken)
            .ConfigureAwait(false);
    }
}
