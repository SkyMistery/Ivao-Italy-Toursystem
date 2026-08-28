using Microsoft.EntityFrameworkCore;
using TourSystem.Domain.Entities;
using TourSystem.Infrastructure.Persistence;

namespace TourSystem.IntegrationTests.Persistence;

/// <summary>
/// Prova che il modello EF regga sullo schema vero, non su uno inventato da EF.
/// Il bersaglio è il caso difficile: <c>user_role.active_key</c> è una colonna
/// generata STORED, ed è il server — non il codice — a impedire due ruoli attivi.
/// Richiede il database di sviluppo: <c>docker compose up -d</c>.
/// </summary>
public sealed class SchemaContractTests : IDisposable
{
    private static readonly string ConnectionString =
        Environment.GetEnvironmentVariable("TOURSYSTEM_TEST_DB")
        ?? "Server=localhost;Port=3307;Database=toursystem;User Id=root;Password=dev";

    private readonly TourSystemDbContext _db = new(
        new DbContextOptionsBuilder<TourSystemDbContext>()
            .UseMySql(ConnectionString, new MariaDbServerVersion(new Version(11, 4, 0)))
            .Options);

    [Fact]
    public async Task IlServerCalcolaLaColonnaGenerataEDannaIlDoppioRuoloAttivo()
    {
        await using var tx = await _db.Database.BeginTransactionAsync();

        var division = new Division
        {
            Code = $"T{Random.Shared.Next(1000, 9999)}",
            Name = "Divisione di prova",
            Timezone = "Europe/Rome",
            SettingsJson = """{"lang":["en","it"]}""",
            CreatedAt = DateTime.UtcNow,
        };
        _db.Divisions.Add(division);
        await _db.SaveChangesAsync();

        Assert.True(division.Id > 0, "l'id deve arrivare dall'AUTO_INCREMENT");

        var user = new AppUser { Vid = 663929, DivisionId = division.Id, CreatedAt = DateTime.UtcNow };
        _db.Users.Add(user);
        await _db.SaveChangesAsync();

        var role = new UserRole
        {
            Vid = user.Vid,
            DivisionId = division.Id,
            Role = "tour_manager",
            Source = "staff_position",
            SourceRef = "IT-FOA3",
            GrantedAt = DateTime.UtcNow,
        };
        _db.UserRoles.Add(role);
        await _db.SaveChangesAsync();

        // 1. la colonna generata torna indietro calcolata dal server
        await _db.Entry(role).ReloadAsync();
        Assert.Equal($"{user.Vid}|{division.Id}|tour_manager", role.ActiveKey);

        // 2. lo stesso ruolo, ancora attivo: lo rifiuta il server (1062), non noi
        _db.UserRoles.Add(new UserRole
        {
            Vid = user.Vid,
            DivisionId = division.Id,
            Role = "tour_manager",
            Source = "manual",
            Reason = "doppione",
            GrantedAt = DateTime.UtcNow,
        });
        await Assert.ThrowsAsync<DbUpdateException>(() => _db.SaveChangesAsync());

        _db.ChangeTracker.Clear();
        await tx.RollbackAsync();
    }

    [Fact]
    public async Task RevocatoIlRuolo_LaColonnaGenerataDiventaNullEIlRuoloSiPuoRiassegnare()
    {
        await using var tx = await _db.Database.BeginTransactionAsync();

        var division = new Division
        {
            Code = $"T{Random.Shared.Next(1000, 9999)}",
            Name = "Divisione di prova",
            Timezone = "Europe/Rome",
            SettingsJson = "{}",
            CreatedAt = DateTime.UtcNow,
        };
        _db.Divisions.Add(division);
        var user = new AppUser { Vid = 663930, DivisionId = null, CreatedAt = DateTime.UtcNow };
        _db.Users.Add(user);
        await _db.SaveChangesAsync();
        user.DivisionId = division.Id;

        var role = new UserRole
        {
            Vid = user.Vid,
            DivisionId = division.Id,
            Role = "validator",
            Source = "staff_position",
            GrantedAt = DateTime.UtcNow,
        };
        _db.UserRoles.Add(role);
        await _db.SaveChangesAsync();

        role.RevokedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();
        await _db.Entry(role).ReloadAsync();

        Assert.Null(role.ActiveKey);

        // il ruolo revocato esce dal vincolo: si può riassegnare
        _db.UserRoles.Add(new UserRole
        {
            Vid = user.Vid,
            DivisionId = division.Id,
            Role = "validator",
            Source = "manual",
            Reason = "riassegnato dopo revoca",
            GrantedAt = DateTime.UtcNow,
        });
        await _db.SaveChangesAsync();

        _db.ChangeTracker.Clear();
        await tx.RollbackAsync();
    }

    public void Dispose() => _db.Dispose();
}
