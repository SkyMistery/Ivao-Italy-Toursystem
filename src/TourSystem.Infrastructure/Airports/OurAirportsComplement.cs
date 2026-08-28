using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Logging;
using TourSystem.Application.Airports;
using TourSystem.Domain.Entities;
using TourSystem.Infrastructure.Persistence;

namespace TourSystem.Infrastructure.Airports;

/// <summary>Che cosa ha aggiunto il complemento.</summary>
/// <param name="AirportsAdded">Aeroporti che IVAO non conosceva.</param>
/// <param name="AirportsPatched">Righe IVAO a cui è stato riempito un buco.</param>
/// <param name="RunwaysAdded">Testate per aeroporti di cui IVAO non ha piste in cache.</param>
public sealed record ComplementResult(int AirportsAdded, int AirportsPatched, int RunwaysAdded);

/// <summary>
/// OurAirports come <b>paracadute</b> di IVAO (ADR-049, rettifica del
/// 28/08/2026). Non è una seconda fonte alla pari: è un complemento, con una
/// regola di precedenza che vale sempre.
/// <list type="bullet">
///   <item><b>IVAO vince su ciò che ha.</b> Coordinate, nome, variazione
///   magnetica, FIR: se IVAO li ha, restano i suoi. È il catalogo contro cui la
///   rete valida i voli.</item>
///   <item><b>OurAirports riempie i buchi.</b> Un IATA che IVAO non ha — o che
///   aveva scritto male, e che all'ingresso è diventato NULL — un'elevazione che
///   manca, un nome vuoto.</item>
///   <item><b>OurAirports aggiunge ciò che IVAO non conosce</b>, marcato
///   <c>source='ourairports'</c>: così l'authoring può avvisare che quel tour
///   punta a un aeroporto che la rete non ha in catalogo.</item>
///   <item><b>Le piste di OurAirports sono una base di partenza</b>: coprono
///   subito gli aeroporti a cui non abbiamo ancora chiesto le piste a IVAO, e
///   vengono sostituite dalle sue appena qualcuno le chiede.</item>
/// </list>
/// </summary>
public sealed partial class OurAirportsComplement(
    TourSystemDbContext db,
    HttpClient http,
    AirportsOptions options,
    TimeProvider clock,
    ILogger<OurAirportsComplement> logger)
{
    private const int BatchSize = 500;

    public async Task<ComplementResult> ComplementAsync(CancellationToken cancellationToken)
    {
        // Si scarica su file prima di scrivere una riga: se la rete cade a metà,
        // cade prima di aver toccato il database.
        var airportsFile = await DownloadAsync(options.OurAirportsAirportsUrl, cancellationToken)
            .ConfigureAwait(false);
        var runwaysFile = await DownloadAsync(options.OurAirportsRunwaysUrl, cancellationToken)
            .ConfigureAwait(false);

        try
        {
            using var airports = new StreamReader(airportsFile);
            using var runways = new StreamReader(runwaysFile);

            return await ApplyAsync(
                airports, runways, clock.GetUtcNow().UtcDateTime, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            TryDelete(airportsFile);
            TryDelete(runwaysFile);
        }
    }

    /// <summary>La parte che tocca il database, separata dalla rete: è ciò che si prova.</summary>
    public async Task<ComplementResult> ApplyAsync(
        TextReader airportsCsv,
        TextReader runwaysCsv,
        DateTime syncedAt,
        CancellationToken cancellationToken)
    {
        var connection = db.Database.GetDbConnection();
        var ownsConnection = connection.State != System.Data.ConnectionState.Open;

        if (ownsConnection)
        {
            await db.Database.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        }

        var transaction = db.Database.CurrentTransaction?.GetDbTransaction();

        try
        {
            var before = await CountAsync(connection, transaction,
                "SELECT COUNT(*) FROM airport_cache", cancellationToken).ConfigureAwait(false);

            var patched = await MergeAirportsAsync(
                connection, transaction,
                OurAirportsParser.ParseAirports(airportsCsv, syncedAt),
                cancellationToken).ConfigureAwait(false);

            var after = await CountAsync(connection, transaction,
                "SELECT COUNT(*) FROM airport_cache", cancellationToken).ConfigureAwait(false);

            var added = after - before;
            var runways = await MergeRunwaysAsync(
                connection, transaction,
                OurAirportsParser.ParseRunways(runwaysCsv),
                syncedAt, cancellationToken).ConfigureAwait(false);

            var result = new ComplementResult(added, patched - added, runways);
            LogComplemented(logger, result.AirportsAdded, result.AirportsPatched, result.RunwaysAdded);
            return result;
        }
        finally
        {
            if (ownsConnection)
            {
                await db.Database.CloseConnectionAsync().ConfigureAwait(false);
            }
        }
    }

    /// <summary>
    /// Una sola istruzione fa entrambe le cose: inserisce l'aeroporto se manca,
    /// e se c'è riempie <b>solo</b> i campi nulli. Il <c>COALESCE</c> sul valore
    /// esistente è ciò che rende IVAO prioritario senza doverlo rileggere prima.
    /// Coordinate, variazione magnetica, FIR e <c>source</c> non si toccano mai.
    /// </summary>
    private static async Task<int> MergeAirportsAsync(
        DbConnection connection,
        DbTransaction? transaction,
        IEnumerable<Airport> airports,
        CancellationToken cancellationToken)
    {
        const string update =
            " ON DUPLICATE KEY UPDATE "
            + "iata = COALESCE(airport_cache.iata, VALUES(iata)),"
            + "name = COALESCE(airport_cache.name, VALUES(name)),"
            + "country = COALESCE(airport_cache.country, VALUES(country)),"
            + "elevation_ft = COALESCE(airport_cache.elevation_ft, VALUES(elevation_ft))";

        var touched = 0;

        foreach (var batch in airports.Chunk(BatchSize))
        {
            using var command = connection.CreateCommand();
            command.Transaction = transaction;

            var values = new List<string>(batch.Length);
            for (var i = 0; i < batch.Length; i++)
            {
                var a = batch[i];
                values.Add($"(@i{i},@a{i},@n{i},@c{i},@lat{i},@lon{i},@e{i},@src{i},@s{i})");
                Add(command, $"@i{i}", a.Icao);
                Add(command, $"@a{i}", a.Iata);
                Add(command, $"@n{i}", a.Name);
                Add(command, $"@c{i}", a.Country);
                Add(command, $"@lat{i}", a.Lat);
                Add(command, $"@lon{i}", a.Lon);
                Add(command, $"@e{i}", a.ElevationFt);
                Add(command, $"@src{i}", AirportSources.OurAirports);
                Add(command, $"@s{i}", a.SyncedAt);
            }

            command.CommandText =
                "INSERT INTO airport_cache (icao,iata,name,country,lat,lon,elevation_ft,source,synced_at) VALUES "
                + string.Join(',', values) + update;

            await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
            touched += batch.Length;
        }

        return touched;
    }

    /// <summary>
    /// Le testate si aggiungono solo dove IVAO non ne ha già date, e solo per
    /// aeroporti in catalogo — la chiave esterna rifiuterebbe gli altri. La prua
    /// vera diventa magnetica usando la variazione dell'aeroporto: senza quella,
    /// la riga si scrive lo stesso ma con la prua nulla, che è più onesto di un
    /// numero che significa un'altra cosa.
    /// </summary>
    private async Task<int> MergeRunwaysAsync(
        DbConnection connection,
        DbTransaction? transaction,
        IEnumerable<OurAirportsRunway> runways,
        DateTime syncedAt,
        CancellationToken cancellationToken)
    {
        var variations = await db.Airports
            .Select(a => new { a.Icao, a.MagneticVariation })
            .ToDictionaryAsync(a => a.Icao, a => a.MagneticVariation, StringComparer.Ordinal, cancellationToken)
            .ConfigureAwait(false);

        var covered = await db.Runways
            .Where(r => r.Source == AirportSources.Ivao)
            .Select(r => r.Icao)
            .Distinct()
            .ToListAsync(cancellationToken).ConfigureAwait(false);

        var skip = new HashSet<string>(covered, StringComparer.Ordinal);

        var usable = runways
            .Where(r => variations.ContainsKey(r.Icao) && !skip.Contains(r.Icao))
            .Select(r => new Runway
            {
                Icao = r.Icao,
                Ident = r.Ident,
                LatThreshold = r.LatThreshold,
                LonThreshold = r.LonThreshold,
                BearingMagneticDeg = OurAirportsParser.ToMagnetic(
                    r.TrueHeadingDeg, variations[r.Icao]),
                LengthFt = r.LengthFt,
                Source = AirportSources.OurAirports,
                SyncedAt = syncedAt,
            });

        const string update =
            " ON DUPLICATE KEY UPDATE lat_thr=VALUES(lat_thr),lon_thr=VALUES(lon_thr),"
            + "bearing_mag_deg=VALUES(bearing_mag_deg),length_ft=VALUES(length_ft),"
            + "source=VALUES(source),synced_at=VALUES(synced_at)";

        var written = 0;

        foreach (var batch in usable.Chunk(BatchSize))
        {
            using var command = connection.CreateCommand();
            command.Transaction = transaction;

            var values = new List<string>(batch.Length);
            for (var i = 0; i < batch.Length; i++)
            {
                var r = batch[i];
                values.Add($"(@i{i},@d{i},@lat{i},@lon{i},@b{i},@l{i},@src{i},@s{i})");
                Add(command, $"@i{i}", r.Icao);
                Add(command, $"@d{i}", r.Ident);
                Add(command, $"@lat{i}", r.LatThreshold);
                Add(command, $"@lon{i}", r.LonThreshold);
                Add(command, $"@b{i}", r.BearingMagneticDeg);
                Add(command, $"@l{i}", r.LengthFt);
                Add(command, $"@src{i}", r.Source);
                Add(command, $"@s{i}", r.SyncedAt);
            }

            command.CommandText =
                "INSERT INTO runway_cache (icao,ident,lat_thr,lon_thr,bearing_mag_deg,length_ft,source,synced_at) VALUES "
                + string.Join(',', values) + update;

            await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
            written += batch.Length;
        }

        return written;
    }

    private static async Task<int> CountAsync(
        DbConnection connection, DbTransaction? transaction, string sql, CancellationToken cancellationToken)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = sql;

        var value = await command.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false);
        return Convert.ToInt32(value, System.Globalization.CultureInfo.InvariantCulture);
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
            // Un file temporaneo che resta non è un motivo per far fallire nulla.
        }
    }

    [LoggerMessage(
        Level = LogLevel.Information,
        Message = "Complemento OurAirports: {Added} aeroporti che IVAO non conosce, "
                  + "{Patched} righe completate, {Runways} testate di pista aggiunte.")]
    private static partial void LogComplemented(ILogger logger, int added, int patched, int runways);
}
