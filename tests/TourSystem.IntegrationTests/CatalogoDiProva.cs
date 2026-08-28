using Microsoft.EntityFrameworkCore;
using TourSystem.Domain.Entities;
using TourSystem.Infrastructure.Persistence;

namespace TourSystem.IntegrationTests;

/// <summary>
/// I quattro aeroporti che i test dell'authoring usano, messi nella cache
/// <b>dal test stesso</b>.
/// <para>
/// Serviva e nessuno lo sapeva: sul PC di sviluppo <c>airport_cache</c> è piena
/// perché l'applicazione l'ha sincronizzata da IVAO, e dodici test passavano
/// appoggiandosi a uno stato che nessuno aveva messo lì apposta. Su un database
/// appena creato da <c>schema.sql</c> — cioè in CI, e su qualunque macchina
/// nuova — la tabella è vuota, ogni ICAO risulta fuori catalogo e quei test
/// diventano rossi. L'ha trovato la prima esecuzione della CI.
/// </para>
/// <para>
/// Inserisce solo ciò che manca, così funziona anche dove il catalogo vero c'è
/// già. Le coordinate sono quelle reali: le distanze calcolate dai test sono
/// numeri veri, e devono restare confrontabili.
/// </para>
/// </summary>
internal static class CatalogoDiProva
{
    private static readonly (string Icao, string Nome, double Lat, double Lon)[] Aeroporti =
    [
        ("LIME", "Milano Orio al Serio", 45.6739, 9.7042),
        ("LFLJ", "Courchevel", 45.396999, 6.63472),
        ("LIRF", "Roma Fiumicino", 41.8002777778, 12.2388888889),
        ("LIML", "Milano Linate", 45.4451, 9.27674),
    ];

    public static async Task AssicuraAsync(TourSystemDbContext db, CancellationToken cancellationToken)
    {
        var codici = Aeroporti.Select(a => a.Icao).ToList();

        var presenti = await db.Airports
            .Where(a => codici.Contains(a.Icao))
            .Select(a => a.Icao)
            .ToListAsync(cancellationToken);

        var mancanti = Aeroporti
            .Where(a => !presenti.Contains(a.Icao, StringComparer.OrdinalIgnoreCase))
            .ToList();

        if (mancanti.Count == 0)
        {
            return;
        }

        foreach (var (icao, nome, lat, lon) in mancanti)
        {
            db.Airports.Add(new Airport
            {
                Icao = icao,
                Name = nome,
                Country = icao.StartsWith("LI", StringComparison.Ordinal) ? "IT" : "FR",
                Lat = lat,
                Lon = lon,
                Source = AirportSources.Ivao,
                SyncedAt = DateTime.UtcNow,
            });
        }

        await db.SaveChangesAsync(cancellationToken);
    }
}
