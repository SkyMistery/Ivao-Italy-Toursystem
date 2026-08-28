using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using TourSystem.Application.Airports;

namespace TourSystem.Infrastructure.Airports;

/// <summary>
/// Allinea la cache aeroporti all'avvio, se serve. Non blocca la partenza
/// dell'applicazione: 16 MB su una linea lenta sono minuti, e un sito che non
/// risponde perché sta scaricando un CSV è un sito rotto.
/// <para>
/// È il posto giusto <b>oggi</b>. Quando ci sara' il cron di Plesk su
/// <c>/internal/tick</c> (§9.3), questo lavoro si sposta lì: su un hosting
/// condiviso il processo puo' essere fermato per inattivita', e con lui i
/// servizi in background.
/// </para>
/// </summary>
internal sealed partial class AirportCacheHostedService(
    IServiceScopeFactory scopes,
    AirportsOptions options,
    ILogger<AirportCacheHostedService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!options.SyncOnStartup)
        {
            return;
        }

        try
        {
            await using var scope = scopes.CreateAsyncScope();
            var sync = scope.ServiceProvider.GetRequiredService<AirportCacheSynchroniser>();

            if (!await sync.IsStaleAsync(stoppingToken).ConfigureAwait(false))
            {
                return;
            }

            await sync.SynchroniseAsync(stoppingToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            // L'applicazione si sta fermando: non e' un errore.
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException or TimeoutException)
        {
            // La fonte e' fuori dal nostro controllo. Una cache vecchia e' un
            // problema minore di un avvio che fallisce: si riprova al prossimo giro.
            LogSyncFailed(logger, ex);
        }
    }

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "Allineamento della cache aeroporti non riuscito: si riprova al prossimo avvio.")]
    private static partial void LogSyncFailed(ILogger logger, Exception exception);
}
