using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Logging;
using TourSystem.Application.Airports;
using TourSystem.Domain.Entities;
using TourSystem.Infrastructure.Persistence;

namespace TourSystem.Infrastructure.Airports;

/// <summary>
/// Allinea <c>airport_cache</c> e <c>runway_cache</c> a OurAirports.
/// <para>
/// Non passa da EF per la scrittura: sono ~80.000 aeroporti e ~90.000 testate
/// di pista, e il tracciamento delle modifiche costerebbe minuti e centinaia di
/// megabyte per un lavoro che il server fa in una manciata di
/// <c>INSERT … ON DUPLICATE KEY UPDATE</c>.
/// </para>
/// </summary>
public sealed partial class AirportCacheSynchroniser(
    TourSystemDbContext db,
    HttpClient http,
    AirportsOptions options,
    TimeProvider clock,
    ILogger<AirportCacheSynchroniser> logger)
{
    /// <summary>
    /// Righe per statement. Poche centinaia tengono la query sotto i limiti dei
    /// segnaposto e la memoria bassa; di più non fa guadagnare nulla.
    /// </summary>
    private const int BatchSize = 500;

    public async Task<bool> IsStaleAsync(CancellationToken cancellationToken)
    {
        var newest = await db.Airports
            .OrderByDescending(a => a.SyncedAt)
            .Select(a => (DateTime?)a.SyncedAt)
            .FirstOrDefaultAsync(cancellationToken).ConfigureAwait(false);

        return newest is null
               || newest.Value.AddDays(options.RefreshAfterDays) < clock.GetUtcNow().UtcDateTime;
    }

    public async Task<AirportSyncResult> SynchroniseAsync(CancellationToken cancellationToken)
    {
        // Si scarica su file prima di scrivere una riga: se la rete cade a metà,
        // cade prima di aver toccato il database, non dopo.
        var airportsFile = await DownloadAsync(options.AirportsUrl, cancellationToken).ConfigureAwait(false);
        var runwaysFile = await DownloadAsync(options.RunwaysUrl, cancellationToken).ConfigureAwait(false);

        try
        {
            using var airports = new StreamReader(airportsFile);
            using var runways = new StreamReader(runwaysFile);

            return await ImportAsync(
                airports, runways, clock.GetUtcNow().UtcDateTime, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            TryDelete(airportsFile);
            TryDelete(runwaysFile);
        }
    }

    /// <summary>
    /// La parte che tocca il database, separata dal download: è ciò che permette
    /// di provarla con tre righe di CSV invece che con sedici megabyte.
    /// </summary>
    public async Task<AirportSyncResult> ImportAsync(
        TextReader airportsCsv,
        TextReader runwaysCsv,
        DateTime syncedAt,
        CancellationToken cancellationToken)
    {
        // Se la connessione è già aperta — un test dentro una transazione, un
        // caso d'uso più grande — non è nostra e non va chiusa.
        var connection = db.Database.GetDbConnection();
        var ownsConnection = connection.State != System.Data.ConnectionState.Open;

        if (ownsConnection)
        {
            await db.Database.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        }

        // Un DbCommand creato a mano non entra da solo nella transazione aperta
        // da EF: MySqlConnector lo rifiuta con "not the connection's active
        // transaction". Va passata esplicitamente a ogni comando.
        var transaction = db.Database.CurrentTransaction?.GetDbTransaction();

        try
        {
            var airports = await UpsertAirportsAsync(
                connection, transaction, OurAirportsParser.ParseAirports(airportsCsv, syncedAt), cancellationToken)
                .ConfigureAwait(false);

            // Le testate hanno una chiave esterna verso gli aeroporti: quelle
            // di un aeroporto che non è in catalogo — chiuso, o senza ICAO —
            // le rifiuterebbe il server, quindi si scartano qui e si contano.
            var known = await LoadKnownIcaoAsync(connection, transaction, cancellationToken).ConfigureAwait(false);

            var (runways, skipped) = await UpsertRunwaysAsync(
                connection, transaction, OurAirportsParser.ParseRunways(runwaysCsv, syncedAt), known, cancellationToken)
                .ConfigureAwait(false);

            LogSynchronised(logger, airports, runways, skipped);
            return new AirportSyncResult(airports, runways, skipped);
        }
        finally
        {
            if (ownsConnection)
            {
                await db.Database.CloseConnectionAsync().ConfigureAwait(false);
            }
        }
    }

    private async Task<string> DownloadAsync(string url, CancellationToken cancellationToken)
    {
        var path = Path.Combine(Path.GetTempPath(), $"toursystem-{Guid.NewGuid():N}.csv");

        using var response = await http
            .GetAsync(url, HttpCompletionOption.ResponseHeadersRead, cancellationToken)
            .ConfigureAwait(false);
        response.EnsureSuccessStatusCode();

        await using var target = File.Create(path);
        await response.Content.CopyToAsync(target, cancellationToken).ConfigureAwait(false);

        return path;
    }

    private static async Task<int> UpsertAirportsAsync(
        DbConnection connection,
        DbTransaction? transaction,
        IEnumerable<Airport> airports,
        CancellationToken cancellationToken)
    {
        const string columns = "(icao,iata,name,country,lat,lon,elevation_ft,synced_at)";
        const string update =
            " ON DUPLICATE KEY UPDATE iata=VALUES(iata),name=VALUES(name),country=VALUES(country),"
            + "lat=VALUES(lat),lon=VALUES(lon),elevation_ft=VALUES(elevation_ft),synced_at=VALUES(synced_at)";

        var written = 0;

        foreach (var batch in airports.Chunk(BatchSize))
        {
            using var command = CreateCommand(connection, transaction);
            var values = new List<string>(batch.Length);

            for (var i = 0; i < batch.Length; i++)
            {
                var a = batch[i];
                values.Add($"(@i{i},@a{i},@n{i},@c{i},@lat{i},@lon{i},@e{i},@s{i})");
                Add(command, $"@i{i}", a.Icao);
                Add(command, $"@a{i}", a.Iata);
                Add(command, $"@n{i}", a.Name);
                Add(command, $"@c{i}", a.Country);
                Add(command, $"@lat{i}", a.Lat);
                Add(command, $"@lon{i}", a.Lon);
                Add(command, $"@e{i}", a.ElevationFt);
                Add(command, $"@s{i}", a.SyncedAt);
            }

            command.CommandText = "INSERT INTO airport_cache " + columns + " VALUES "
                                  + string.Join(',', values) + update;

            await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
            written += batch.Length;
        }

        return written;
    }

    private static async Task<(int Written, int Skipped)> UpsertRunwaysAsync(
        DbConnection connection,
        DbTransaction? transaction,
        IEnumerable<Runway> runways,
        HashSet<string> knownIcao,
        CancellationToken cancellationToken)
    {
        const string columns = "(icao,ident,lat_thr,lon_thr,heading_deg,length_ft,synced_at)";
        const string update =
            " ON DUPLICATE KEY UPDATE lat_thr=VALUES(lat_thr),lon_thr=VALUES(lon_thr),"
            + "heading_deg=VALUES(heading_deg),length_ft=VALUES(length_ft),synced_at=VALUES(synced_at)";

        var written = 0;
        var skipped = 0;

        var usable = runways.Where(r =>
        {
            if (knownIcao.Contains(r.Icao))
            {
                return true;
            }

            skipped++;
            return false;
        });

        foreach (var batch in usable.Chunk(BatchSize))
        {
            using var command = CreateCommand(connection, transaction);
            var values = new List<string>(batch.Length);

            for (var i = 0; i < batch.Length; i++)
            {
                var r = batch[i];
                values.Add($"(@i{i},@d{i},@lat{i},@lon{i},@h{i},@l{i},@s{i})");
                Add(command, $"@i{i}", r.Icao);
                Add(command, $"@d{i}", r.Ident);
                Add(command, $"@lat{i}", r.LatThreshold);
                Add(command, $"@lon{i}", r.LonThreshold);
                Add(command, $"@h{i}", r.HeadingDeg);
                Add(command, $"@l{i}", r.LengthFt);
                Add(command, $"@s{i}", r.SyncedAt);
            }

            command.CommandText = "INSERT INTO runway_cache " + columns + " VALUES "
                                  + string.Join(',', values) + update;

            await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
            written += batch.Length;
        }

        return (written, skipped);
    }

    private static async Task<HashSet<string>> LoadKnownIcaoAsync(
        DbConnection connection, DbTransaction? transaction, CancellationToken cancellationToken)
    {
        var known = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        using var command = CreateCommand(connection, transaction);
        command.CommandText = "SELECT icao FROM airport_cache";

        await using var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
        {
            known.Add(reader.GetString(0));
        }

        return known;
    }

    private static DbCommand CreateCommand(DbConnection connection, DbTransaction? transaction)
    {
        var command = connection.CreateCommand();
        command.Transaction = transaction;
        return command;
    }

    /// <summary>
    /// I valori passano sempre come parametri: un nome di aeroporto contiene
    /// apostrofi e virgolette, e concatenarli nel testo della query sarebbe una
    /// SQL injection scritta da noi con dati altrui.
    /// </summary>
    private static void Add(DbCommand command, string name, object? value)
    {
        var parameter = command.CreateParameter();
        parameter.ParameterName = name;
        parameter.Value = value ?? DBNull.Value;
        command.Parameters.Add(parameter);
    }

    private static void TryDelete(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (IOException)
        {
            // Un file temporaneo che resta non è un motivo per far fallire un sync.
        }
    }

    [LoggerMessage(
        Level = LogLevel.Information,
        Message = "Cache aeroporti allineata: {Airports} aeroporti, {Runways} testate di pista, "
                  + "{Skipped} testate scartate perché l'aeroporto non è in catalogo.")]
    private static partial void LogSynchronised(ILogger logger, int airports, int runways, int skipped);
}
