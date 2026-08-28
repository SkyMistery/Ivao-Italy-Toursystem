using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Logging;
using TourSystem.Application.Airports;
using TourSystem.Domain.Entities;
using TourSystem.Infrastructure.Ivao;
using TourSystem.Infrastructure.Persistence;

namespace TourSystem.Infrastructure.Airports;

/// <summary>
/// Allinea <c>airport_cache</c> e <c>runway_cache</c> all'API IVAO (ADR-049).
/// <para>
/// Gli aeroporti arrivano <b>tutti in una richiesta</b>. Le piste no: IVAO le
/// espone per aeroporto, e prenderle per tutti sarebbe ventiduemila richieste.
/// Si prendono quindi <b>su richiesta</b>, per gli aeroporti che i tour citano
/// davvero — qualche centinaio — ed è anche il motivo per cui restano fresche.
/// </para>
/// <para>
/// La scrittura non passa da EF: sono ventiduemila righe, e il tracciamento
/// delle modifiche costerebbe minuti per un lavoro che il server fa in una
/// manciata di <c>INSERT … ON DUPLICATE KEY UPDATE</c>.
/// </para>
/// </summary>
public sealed partial class AirportCatalogueSynchroniser(
    TourSystemDbContext db,
    IvaoApiClient ivao,
    AirportsOptions options,
    TimeProvider clock,
    ILogger<AirportCatalogueSynchroniser> logger)
{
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

    public async Task<int> SynchroniseAirportsAsync(CancellationToken cancellationToken)
    {
        var dtos = await ivao
            .GetAsync<List<IvaoAirportDto>>("/v2/airports/all", cancellationToken)
            .ConfigureAwait(false)
            ?? throw new InvalidOperationException("L'API IVAO ha risposto senza elenco aeroporti.");

        var syncedAt = clock.GetUtcNow().UtcDateTime;
        var written = await ImportAirportsAsync(
            IvaoAirportMapper.ToAirports(dtos, syncedAt), cancellationToken).ConfigureAwait(false);

        LogAirportsSynchronised(logger, dtos.Count, written);
        return written;
    }

    /// <summary>
    /// Si assicura che le piste degli aeroporti indicati siano in cache e non
    /// vecchie. Chiede a IVAO <b>solo</b> quelle che mancano o sono scadute: è
    /// il metodo che chiameranno l'authoring e la validazione.
    /// </summary>
    public async Task<int> EnsureRunwaysAsync(
        IEnumerable<string> icaoCodes, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(icaoCodes);

        var wanted = icaoCodes
            .Where(c => !string.IsNullOrWhiteSpace(c))
            .Select(c => c.Trim().ToUpperInvariant())
            .Distinct(StringComparer.Ordinal)
            .ToList();

        if (wanted.Count == 0)
        {
            return 0;
        }

        var now = clock.GetUtcNow().UtcDateTime;
        var threshold = now.AddDays(-options.RunwayRefreshAfterDays);

        // Chi ha piste recenti DI IVAO non si richiede. Quelle di OurAirports
        // sono un ripiego: un aeroporto coperto solo da quelle va comunque
        // chiesto, ed è così che il ripiego viene sostituito appena serve.
        var fresh = await db.Runways
            .Where(r => wanted.Contains(r.Icao)
                        && r.Source == AirportSources.Ivao
                        && r.SyncedAt > threshold)
            .Select(r => r.Icao)
            .Distinct()
            .ToListAsync(cancellationToken).ConfigureAwait(false);

        // E chi non è in catalogo non si chiede affatto: la chiave esterna lo
        // rifiuterebbe, e sarebbe una richiesta buttata.
        var known = await db.Airports
            .Where(a => wanted.Contains(a.Icao))
            .Select(a => a.Icao)
            .ToListAsync(cancellationToken).ConfigureAwait(false);

        var missing = wanted
            .Except(fresh, StringComparer.Ordinal)
            .Intersect(known, StringComparer.Ordinal)
            .ToList();

        var written = 0;

        foreach (var icao in missing)
        {
            var dtos = await ivao
                .GetAsync<List<IvaoRunwayDto>>($"/v2/airports/{icao}/runways", cancellationToken)
                .ConfigureAwait(false);

            if (dtos is null or { Count: 0 })
            {
                continue;
            }

            written += await ImportRunwaysAsync(
                IvaoAirportMapper.ToRunways(dtos, icao, now), cancellationToken).ConfigureAwait(false);
        }

        LogRunwaysSynchronised(logger, missing.Count, written);
        return written;
    }

    /// <summary>La parte che tocca il database, separata dalla rete: è ciò che si può provare.</summary>
    public async Task<int> ImportAirportsAsync(
        IEnumerable<Airport> airports, CancellationToken cancellationToken)
    {
        const string update =
            " ON DUPLICATE KEY UPDATE iata=VALUES(iata),name=VALUES(name),country=VALUES(country),"
            + "lat=VALUES(lat),lon=VALUES(lon),elevation_ft=VALUES(elevation_ft),"
            + "magnetic_var=VALUES(magnetic_var),transition_altitude=VALUES(transition_altitude),"
            + "center_id=VALUES(center_id),is_military=VALUES(is_military),"
            + "is_active=VALUES(is_active),source=VALUES(source),synced_at=VALUES(synced_at)";

        return await WriteAsync(airports, BuildAirportBatch, update, cancellationToken).ConfigureAwait(false);

        static string BuildAirportBatch(DbCommand command, Airport[] batch)
        {
            var values = new List<string>(batch.Length);
            for (var i = 0; i < batch.Length; i++)
            {
                var a = batch[i];
                values.Add($"(@i{i},@a{i},@n{i},@c{i},@lat{i},@lon{i},@e{i},@m{i},@t{i},@f{i},@mil{i},@act{i},@src{i},@s{i})");
                Add(command, $"@i{i}", a.Icao);
                Add(command, $"@a{i}", a.Iata);
                Add(command, $"@n{i}", a.Name);
                Add(command, $"@c{i}", a.Country);
                Add(command, $"@lat{i}", a.Lat);
                Add(command, $"@lon{i}", a.Lon);
                Add(command, $"@e{i}", a.ElevationFt);
                Add(command, $"@m{i}", a.MagneticVariation);
                Add(command, $"@t{i}", a.TransitionAltitude);
                Add(command, $"@f{i}", a.CenterId);
                Add(command, $"@mil{i}", a.IsMilitary);
                Add(command, $"@act{i}", a.IsActive);
                Add(command, $"@src{i}", AirportSources.Ivao);
                Add(command, $"@s{i}", a.SyncedAt);
            }

            return "INSERT INTO airport_cache (icao,iata,name,country,lat,lon,elevation_ft,"
                   + "magnetic_var,transition_altitude,center_id,is_military,is_active,source,synced_at) VALUES "
                   + string.Join(',', values);
        }
    }

    public async Task<int> ImportRunwaysAsync(
        IEnumerable<Runway> runways, CancellationToken cancellationToken)
    {
        const string update =
            " ON DUPLICATE KEY UPDATE lat_thr=VALUES(lat_thr),lon_thr=VALUES(lon_thr),"
            + "bearing_mag_deg=VALUES(bearing_mag_deg),length_ft=VALUES(length_ft),"
            + "width_ft=VALUES(width_ft),elevation_ft=VALUES(elevation_ft),"
            + "source=VALUES(source),synced_at=VALUES(synced_at)";

        return await WriteAsync(runways, BuildRunwayBatch, update, cancellationToken).ConfigureAwait(false);

        static string BuildRunwayBatch(DbCommand command, Runway[] batch)
        {
            var values = new List<string>(batch.Length);
            for (var i = 0; i < batch.Length; i++)
            {
                var r = batch[i];
                values.Add($"(@i{i},@d{i},@lat{i},@lon{i},@b{i},@l{i},@w{i},@e{i},@src{i},@s{i})");
                Add(command, $"@i{i}", r.Icao);
                Add(command, $"@d{i}", r.Ident);
                Add(command, $"@lat{i}", r.LatThreshold);
                Add(command, $"@lon{i}", r.LonThreshold);
                Add(command, $"@b{i}", r.BearingMagneticDeg);
                Add(command, $"@l{i}", r.LengthFt);
                Add(command, $"@w{i}", r.WidthFt);
                Add(command, $"@e{i}", r.ElevationFt);
                Add(command, $"@src{i}", AirportSources.Ivao);
                Add(command, $"@s{i}", r.SyncedAt);
            }

            return "INSERT INTO runway_cache (icao,ident,lat_thr,lon_thr,bearing_mag_deg,"
                   + "length_ft,width_ft,elevation_ft,source,synced_at) VALUES " + string.Join(',', values);
        }
    }

    private async Task<int> WriteAsync<T>(
        IEnumerable<T> rows,
        Func<DbCommand, T[], string> build,
        string update,
        CancellationToken cancellationToken)
    {
        var connection = db.Database.GetDbConnection();
        var ownsConnection = connection.State != System.Data.ConnectionState.Open;

        if (ownsConnection)
        {
            await db.Database.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        }

        // Un DbCommand creato a mano non entra da solo nella transazione aperta
        // da EF: MySqlConnector lo rifiuta. Va passata a ogni comando.
        var transaction = db.Database.CurrentTransaction?.GetDbTransaction();
        var written = 0;

        try
        {
            foreach (var batch in rows.Chunk(BatchSize))
            {
                using var command = connection.CreateCommand();
                command.Transaction = transaction;
                command.CommandText = build(command, batch) + update;

                await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
                written += batch.Length;
            }
        }
        finally
        {
            if (ownsConnection)
            {
                await db.Database.CloseConnectionAsync().ConfigureAwait(false);
            }
        }

        return written;
    }

    /// <summary>
    /// I valori passano sempre come parametri: nei nomi degli aeroporti ci sono
    /// apostrofi, e concatenarli nel testo della query sarebbe una SQL injection
    /// scritta da noi con dati altrui.
    /// </summary>
    private static void Add(DbCommand command, string name, object? value)
    {
        var parameter = command.CreateParameter();
        parameter.ParameterName = name;
        parameter.Value = value ?? DBNull.Value;
        command.Parameters.Add(parameter);
    }

    [LoggerMessage(
        Level = LogLevel.Information,
        Message = "Catalogo aeroporti IVAO: {Received} voci ricevute, {Written} con ICAO valido in cache.")]
    private static partial void LogAirportsSynchronised(ILogger logger, int received, int written);

    [LoggerMessage(
        Level = LogLevel.Information,
        Message = "Piste: {Requested} aeroporti richiesti a IVAO, {Written} testate in cache.")]
    private static partial void LogRunwaysSynchronised(ILogger logger, int requested, int written);
}
