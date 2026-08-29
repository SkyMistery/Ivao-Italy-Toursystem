using System.Reflection;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TourSystem.Application.Airports;
using TourSystem.Application.Authoring;
using TourSystem.Application.Authorization;
using TourSystem.Domain.Entities;
using TourSystem.Domain.Entities.Authoring;
using TourSystem.Domain.Entities.Pireps;
using TourSystem.Infrastructure;
using TourSystem.Infrastructure.Persistence;

namespace TourSystem.IntegrationTests.Persistence;

/// <summary>
/// <see cref="AuthoringVocabulary"/> dichiara di contenere «i valori ammessi,
/// presi dai CHECK dello schema — non reinventati qui». Fino a questo test era
/// una <b>promessa in un commento</b>: nessuno la verificava, e gli stessi valori
/// vivono in quattro posti (le costanti di dominio, gli array del vocabolario, i
/// <c>DEFAULT</c> delle entità e i CHECK del database).
/// <para>
/// Qui la promessa diventa eseguibile: si legge
/// <c>information_schema.CHECK_CONSTRAINTS</c>, si estraggono gli elenchi
/// <c>IN (…)</c> e si pretende che coincidano <b>esattamente</b> con quelli del
/// codice. In tutte e due le direzioni: un valore che il codice conosce e il
/// database rifiuta è un errore a runtime; un valore che il database ammette e il
/// codice ignora è una riga che nessuno saprà leggere.
/// </para>
/// <para>Richiede il database di sviluppo: <c>docker compose up -d</c>.</para>
/// </summary>
public sealed class VocabularyMatchesSchemaTests
{
    private static readonly CancellationToken Ct = CancellationToken.None;

    /// <summary>Il legame fra una colonna del database e l'elenco che il codice usa per essa.</summary>
    public static TheoryData<string, string, string[]> Vocabolari() => new()
    {
        { "tour", "status", CostantiDi(typeof(TourStatuses)) },
        { "tour", "kind", CostantiDi(typeof(TourKinds)) },
        { "season", "status", CostantiDi(typeof(SeasonStatuses)) },
        { "user_role", "source", CostantiDi(typeof(UserRoleSources)) },
        { "airport_cache", "source", CostantiDi(typeof(AirportSources)) },
        { "runway_cache", "source", CostantiDi(typeof(AirportSources)) },
        { "leg_manoeuvre", "type", AuthoringVocabulary.ManoeuvreTypeNames },
        { "leg_manoeuvre", "severity", AuthoringVocabulary.Severities },
        { "tour", "leg_order", AuthoringVocabulary.LegOrders },
        { "tour", "leg_chaining", AuthoringVocabulary.LegChainings },
        { "tour", "completion_mode", AuthoringVocabulary.CompletionModes },
        { "tour", "generation_mode", AuthoringVocabulary.GenerationModes },
        { "tour", "report_deadline_mode", AuthoringVocabulary.DeadlineModes },
        { "pirep", "status", CostantiDi(typeof(PirepStatuses)) },
        { "pirep_transition", "channel", CostantiDi(typeof(TransitionChannels)) },
        { "pilot_record", "severity", CostantiDi(typeof(RecordSeverities)) },
        { "reason_code", "default_severity", AuthoringVocabulary.Severities },
    };

    [Theory]
    [MemberData(nameof(Vocabolari))]
    public async Task IlCodiceConosceEsattamenteIValoriCheIlServerAmmette(
        string tabella, string colonna, string[] nelCodice)
    {
        var nelDatabase = await CaricaElenchiAsync();

        Assert.True(
            nelDatabase.TryGetValue($"{tabella}.{colonna}", out var ammessi),
            $"Nessun CHECK con un elenco IN (…) su {tabella}.{colonna}: o la colonna non è "
            + "più vincolata dal server, e allora il vincolo è tornato nell'applicazione, "
            + "oppure il nome è cambiato.");

        var soloNelCodice = nelCodice.Except(ammessi, StringComparer.Ordinal).ToList();
        var soloNelDatabase = ammessi.Except(nelCodice, StringComparer.Ordinal).ToList();

        Assert.True(
            soloNelCodice.Count == 0 && soloNelDatabase.Count == 0,
            $"{tabella}.{colonna} — il codice e il server non dicono la stessa cosa.\n"
            + $"  scritti nel codice e rifiutati dal server: {Elenca(soloNelCodice)}\n"
            + $"  ammessi dal server e ignoti al codice:    {Elenca(soloNelDatabase)}");
    }

    private static string Elenca(List<string> valori) =>
        valori.Count == 0 ? "—" : string.Join(", ", valori);

    /// <summary>Tutte le <c>public const string</c> di una classe di costanti.</summary>
    private static string[] CostantiDi(Type tipo) =>
        [.. tipo
            .GetFields(BindingFlags.Public | BindingFlags.Static | BindingFlags.FlattenHierarchy)
            .Where(f => f is { IsLiteral: true, IsInitOnly: false } && f.FieldType == typeof(string))
            .Select(f => (string)f.GetRawConstantValue()!)];

    // MariaDB normalizza la clausola: `colonna` in ('a','b'), oppure
    // `colonna` is null or `colonna` in ('a','b') quando la colonna è
    // facoltativa. Sono lo stesso vocabolario, e la seconda forma è la più
    // comune nello schema: escluderla lasciava scoperte proprio le colonne
    // opzionali. Tutto ciò che non ha una di queste due forme — gli invarianti
    // composti, i confronti fra colonne — non è un vocabolario e qui non
    // interessa.
    private static readonly Regex ElencoIn = new(
        @"^(?:`(?<facoltativa>[a-z_]+)`\s+is\s+null\s+or\s+)?"
        + @"`(?<colonna>[a-z_]+)`\s+in\s+\((?<valori>'[^)]*')\)$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    private static readonly Regex Valore = new(
        @"'(?<v>[^']*)'", RegexOptions.CultureInvariant);

    private static async Task<Dictionary<string, string[]>> CaricaElenchiAsync()
    {
        await using var services = new ServiceCollection()
            .AddLogging()
            .AddTourSystemPersistence(
                Environment.GetEnvironmentVariable("TOURSYSTEM_TEST_DB")
                ?? "Server=localhost;Port=3307;Database=toursystem;User Id=root;Password=dev",
                new DivisionOptions { Code = "ZV" },
                new AirportsOptions { SyncOnStartup = false })
            .BuildServiceProvider();

        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<TourSystemDbContext>();

        var elenchi = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase);

        await db.Database.OpenConnectionAsync(Ct);
        try
        {
            using var command = db.Database.GetDbConnection().CreateCommand();
            command.CommandText =
                "SELECT table_name, check_clause FROM information_schema.check_constraints "
                + "WHERE constraint_schema = DATABASE()";

            await using var reader = await command.ExecuteReaderAsync(Ct);
            while (await reader.ReadAsync(Ct))
            {
                var tabella = reader.GetString(0);
                var match = ElencoIn.Match(reader.GetString(1).Trim());

                var facoltativa = match.Groups["facoltativa"];
                var colonna = match.Groups["colonna"].Value;

                // `a is null or `b` in (…)` su due colonne diverse è un
                // invariante, non un vocabolario.
                if (!match.Success
                    || (facoltativa.Success
                        && !string.Equals(facoltativa.Value, colonna, StringComparison.Ordinal)))
                {
                    continue;
                }

                elenchi[$"{tabella}.{match.Groups["colonna"].Value}"] =
                    [.. Valore.Matches(match.Groups["valori"].Value).Select(m => m.Groups["v"].Value)];
            }
        }
        finally
        {
            await db.Database.CloseConnectionAsync();
        }

        return elenchi;
    }
}
