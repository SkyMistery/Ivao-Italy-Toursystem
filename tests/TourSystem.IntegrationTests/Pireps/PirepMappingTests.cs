using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TourSystem.Application.Airports;
using TourSystem.Application.Authorization;
using TourSystem.Domain.Entities;
using TourSystem.Domain.Entities.Pireps;
using TourSystem.Infrastructure;
using TourSystem.Infrastructure.Persistence;

namespace TourSystem.IntegrationTests.Pireps;

/// <summary>
/// Il PIREP scritto e riletto su MariaDB vera. <see cref="ModelMatchesSchemaTests"/>
/// confronta i <i>nomi</i> delle colonne, e non basta: <c>lock_token CHAR(36)</c>
/// è il tipo che Pomelo riserva ai GUID, e con una <c>string</c> sopra il modello
/// non si costruisce affatto — un errore che non si vede a compilare, si vede
/// all'avvio dell'applicazione.
/// <para>
/// Qui si scrivono tutte le colonne che hanno un tipo di riguardo — la data
/// senza ora, il decimale, il token, il JSON, gli orari al millesimo — e si
/// pretende che tornino indietro uguali.
/// </para>
/// </summary>
public sealed class PirepMappingTests
{
    private static readonly CancellationToken Ct = CancellationToken.None;

    private static ServiceProvider BuildServices() =>
        new ServiceCollection()
            .AddLogging()
            .AddTourSystemPersistence(
                Environment.GetEnvironmentVariable("TOURSYSTEM_TEST_DB")
                ?? "Server=localhost;Port=3307;Database=toursystem;User Id=root;Password=dev",
                new DivisionOptions { Code = "ZP" },
                new AirportsOptions { SyncOnStartup = false })
            .BuildServiceProvider();

    [Fact]
    public async Task UnPirepScrittoTornaIndietroUguale()
    {
        await using var services = BuildServices();
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<TourSystemDbContext>();

        await using var tx = await db.Database.BeginTransactionAsync(Ct);

        db.Divisions.Add(new Division
        {
            Code = "ZP", Name = "Divisione di prova", Timezone = "UTC",
            SettingsJson = "{}", CreatedAt = DateTime.UtcNow,
        });
        db.Users.Add(new AppUser { Vid = 999610, CreatedAt = DateTime.UtcNow });
        await db.SaveChangesAsync(Ct);

        var division = await db.Divisions.SingleAsync(d => d.Code == "ZP", Ct);
        var token = Guid.NewGuid();
        var decollo = new DateTime(2027, 3, 14, 21, 45, 30, 123, DateTimeKind.Utc);

        var pirep = new Pirep
        {
            DivisionId = division.Id,
            PilotVid = 999610,
            Status = PirepStatuses.ReadyForReview,
            SubmittedAt = decollo.AddHours(2),
            FlownDay = new DateOnly(2027, 3, 14),
            MatchQuality = 87.25m,
            IsUnmatched = false,
            IsDiverted = true,
            TofDeclared = decollo,
            LdgDeclared = decollo.AddMinutes(95),
            LockToken = token,
            LockExpiresAt = decollo.AddHours(3),
            AssignedToVid = 999611,
            PointsFormulaJson = """{"base":10}""",
            Notes = "Rientrato su LIML per meteo.",
        };

        db.Pireps.Add(pirep);
        await db.SaveChangesAsync(Ct);

        db.PirepTransitions.Add(new PirepTransition
        {
            PirepId = pirep.Id,
            FromStatus = PirepStatuses.Submitted,
            ToStatus = PirepStatuses.ReadyForReview,
            ActorVid = null,
            Channel = TransitionChannels.System,
            At = decollo.AddHours(2),
        });
        await db.SaveChangesAsync(Ct);

        db.ChangeTracker.Clear();
        var riletto = await db.Pireps.SingleAsync(p => p.Id == pirep.Id, Ct);

        Assert.Equal(new DateOnly(2027, 3, 14), riletto.FlownDay);
        Assert.Equal(87.25m, riletto.MatchQuality);
        Assert.Equal(token, riletto.LockToken);
        Assert.True(riletto.IsDiverted);
        Assert.False(riletto.IsUnmatched);
        Assert.Equal(decollo, riletto.TofDeclared);
        Assert.Equal("""{"base":10}""", riletto.PointsFormulaJson);
        Assert.Equal(PirepStatuses.ReadyForReview, riletto.Status);

        var passaggio = await db.PirepTransitions.SingleAsync(t => t.PirepId == pirep.Id, Ct);
        Assert.Equal(TransitionChannels.System, passaggio.Channel);
        Assert.Null(passaggio.ActorVid);

        await tx.RollbackAsync(Ct);
    }
}
