using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TourSystem.Application.Airports;
using TourSystem.Application.Authorization;
using TourSystem.Infrastructure;
using TourSystem.Infrastructure.Persistence;

namespace TourSystem.IntegrationTests.Persistence;

/// <summary>
/// Il contratto fra il modello EF e lo schema vero, promesso in ADR-045: non ci
/// sono migrazioni, quindi <b>niente accorge nessuno</b> se il codice e il
/// database si allontanano. Questo test sì.
/// <para>
/// Guarda in tutte e due le direzioni, perché i due errori sono diversi e
/// falliscono in momenti diversi: una proprietà mappata su una colonna
/// inesistente rompe la <i>lettura</i>, una colonna obbligatoria non mappata
/// rompe la <i>scrittura</i> — e solo quando qualcuno prova a inserire.
/// </para>
/// </summary>
public sealed class ModelMatchesSchemaTests
{
    private static readonly CancellationToken Ct = CancellationToken.None;

    private static ServiceProvider BuildServices() =>
        new ServiceCollection()
            .AddLogging()
            .AddTourSystemPersistence(
                Environment.GetEnvironmentVariable("TOURSYSTEM_TEST_DB")
                ?? "Server=localhost;Port=3307;Database=toursystem;User Id=root;Password=dev",
                new DivisionOptions { Code = "ZX" },
                new AirportsOptions { SyncOnStartup = false })
            .BuildServiceProvider();

    [Fact]
    public async Task OgniColonnaMappataEsisteDavvero()
    {
        await using var services = BuildServices();
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<TourSystemDbContext>();

        var reali = await LoadColumnsAsync(db);
        var mancanti = new List<string>();

        foreach (var entity in db.Model.GetEntityTypes())
        {
            var tabella = entity.GetTableName();
            if (tabella is null || !reali.TryGetValue(tabella, out var colonne))
            {
                mancanti.Add($"{entity.ClrType.Name} → tabella '{tabella}' inesistente");
                continue;
            }

            foreach (var property in entity.GetProperties())
            {
                var colonna = property.GetColumnName();
                if (!colonne.ContainsKey(colonna))
                {
                    mancanti.Add($"{entity.ClrType.Name}.{property.Name} → {tabella}.{colonna}");
                }
            }
        }

        Assert.True(mancanti.Count == 0,
            "Il modello EF mappa colonne che nel database non esistono:\n  "
            + string.Join("\n  ", mancanti));
    }

    [Fact]
    public async Task OgniColonnaObbligatoriaEMappata()
    {
        await using var services = BuildServices();
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<TourSystemDbContext>();

        var reali = await LoadColumnsAsync(db);
        var dimenticate = new List<string>();

        foreach (var entity in db.Model.GetEntityTypes())
        {
            var tabella = entity.GetTableName();
            if (tabella is null || !reali.TryGetValue(tabella, out var colonne))
            {
                continue;
            }

            var mappate = entity.GetProperties()
                .Select(p => p.GetColumnName())
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

            foreach (var (nome, colonna) in colonne)
            {
                // Le colonne generate le calcola il server e non si scrivono; e
                // una colonna con un default puo' essere omessa senza danno.
                if (colonna.IsGenerated || !colonna.IsRequired || colonna.HasDefault)
                {
                    continue;
                }

                if (!mappate.Contains(nome))
                {
                    dimenticate.Add($"{tabella}.{nome} (NOT NULL, senza default) → {entity.ClrType.Name}");
                }
            }
        }

        Assert.True(dimenticate.Count == 0,
            "Il database ha colonne obbligatorie che il modello EF non mappa:\n  "
            + string.Join("\n  ", dimenticate));
    }

    private sealed record ColumnInfo(bool IsRequired, bool HasDefault, bool IsGenerated);

    private static async Task<Dictionary<string, Dictionary<string, ColumnInfo>>> LoadColumnsAsync(
        TourSystemDbContext db)
    {
        var result = new Dictionary<string, Dictionary<string, ColumnInfo>>(StringComparer.OrdinalIgnoreCase);

        await db.Database.OpenConnectionAsync(Ct);
        try
        {
            var connection = db.Database.GetDbConnection();
            using var command = connection.CreateCommand();
            command.CommandText =
                "SELECT table_name, column_name, is_nullable, column_default, extra "
                + "FROM information_schema.columns WHERE table_schema = DATABASE()";

            await using var reader = await command.ExecuteReaderAsync(Ct);
            while (await reader.ReadAsync(Ct))
            {
                var table = reader.GetString(0);
                var column = reader.GetString(1);
                var nullable = reader.GetString(2) == "YES";
                var hasDefault = !await reader.IsDBNullAsync(3, Ct);
                var extra = await reader.IsDBNullAsync(4, Ct) ? "" : reader.GetString(4);

                if (!result.TryGetValue(table, out var columns))
                {
                    columns = new Dictionary<string, ColumnInfo>(StringComparer.OrdinalIgnoreCase);
                    result[table] = columns;
                }

                columns[column] = new ColumnInfo(
                    !nullable,
                    hasDefault,
                    extra.Contains("GENERATED", StringComparison.OrdinalIgnoreCase)
                    || extra.Contains("auto_increment", StringComparison.OrdinalIgnoreCase));
            }
        }
        finally
        {
            await db.Database.CloseConnectionAsync();
        }

        return result;
    }
}
