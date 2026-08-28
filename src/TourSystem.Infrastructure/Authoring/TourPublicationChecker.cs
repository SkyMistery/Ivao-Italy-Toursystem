using System.Globalization;
using Microsoft.EntityFrameworkCore;
using TourSystem.Application.Authoring;
using TourSystem.Application.Authorization;
using TourSystem.Application.Localization;
using TourSystem.Domain.Entities.Authoring;
using TourSystem.Infrastructure.Persistence;

namespace TourSystem.Infrastructure.Authoring;

/// <summary>
/// Tutto quello che va guardato prima di pubblicare un tour. È il posto in cui
/// vivono le regole di <b>§11bis</b>, quelle che il database non può imporre
/// perché riguardano più righe e più tabelle, e che se dimenticate producono
/// «dati coerenti per il database e sbagliati per le persone».
/// <para>
/// L'ultima, la regola 8, non è verificabile nemmeno qui: si può solo
/// <b>ricordarla</b>, mostrando a chi pubblica l'elenco dei parametri che il suo
/// tour cambia rispetto al default. È poco, ma è molto più di niente — ed è
/// esattamente il difetto trovato sul campo il 28/08/2026, con due tour che
/// usavano tolleranze diverse dal regolamento senza che fosse scritto da
/// nessuna parte.
/// </para>
/// </summary>
public sealed class TourPublicationChecker(
    TourSystemDbContext db,
    DivisionOptions division,
    IAirportLookup airports)
{
    public async Task<PublicationReport?> CheckAsync(int tourId, CancellationToken cancellationToken)
    {
        var tour = await db.Tours.SingleOrDefaultAsync(t => t.Id == tourId, cancellationToken)
            .ConfigureAwait(false);

        if (tour is null)
        {
            return null;
        }

        var checks = new List<PublicationCheck>();

        await CheckEnglishAsync(tour, checks, cancellationToken).ConfigureAwait(false);
        await CheckLegsAsync(tour, checks, cancellationToken).ConfigureAwait(false);
        await CheckSubtoursAsync(tour, checks, cancellationToken).ConfigureAwait(false);
        await CheckRotationsAsync(tour, checks, cancellationToken).ConfigureAwait(false);

        return new PublicationReport(tour.Slug, tour.Status, checks, Deviations(tour));
    }

    /// <summary>
    /// §11bis regola 7. Senza l'inglese il fallback cade nel vuoto: un pilota
    /// che non parla italiano vedrebbe una pagina vuota, o peggio, verrebbe
    /// rigettato in base a un regolamento che non può leggere.
    /// </summary>
    private async Task CheckEnglishAsync(
        Tour tour, List<PublicationCheck> checks, CancellationToken cancellationToken)
    {
        var texts = await db.TourTranslations
            .Where(t => t.TourId == tour.Id)
            .ToListAsync(cancellationToken).ConfigureAwait(false);

        var english = texts.Find(t =>
            string.Equals(t.Lang, SupportedLanguages.Fallback, StringComparison.OrdinalIgnoreCase));

        if (english is null || string.IsNullOrWhiteSpace(english.DescriptionHtml))
        {
            checks.Add(new PublicationCheck(
                "english_missing",
                "Manca la descrizione in inglese. L'inglese è il fallback di ogni contenuto: "
                + "senza, chi non parla italiano vede una pagina vuota.",
                PublicationSeverity.Blocking));
        }

        foreach (var lingua in SupportedLanguages.Normalise(division.Languages)
                     .Where(l => !string.Equals(l, SupportedLanguages.Fallback, StringComparison.OrdinalIgnoreCase))
                     .Where(l => !texts.Any(t => string.Equals(t.Lang, l, StringComparison.OrdinalIgnoreCase))))
        {
            checks.Add(new PublicationCheck(
                $"translation_missing_{lingua}",
                $"Manca la traduzione in '{lingua}'. Non blocca — si ricade sull'inglese — "
                + "ma è una lingua che la divisione ha dichiarato di parlare.",
                PublicationSeverity.Warning));
        }
    }

    private async Task CheckLegsAsync(
        Tour tour, List<PublicationCheck> checks, CancellationToken cancellationToken)
    {
        var legs = await db.Legs
            .Where(l => l.TourId == tour.Id && l.IsActive)
            .ToListAsync(cancellationToken).ConfigureAwait(false);

        if (tour.Kind == TourKinds.Container)
        {
            // Un contenitore non ha leg proprie: qui non c'e' niente da guardare.
            return;
        }

        if (legs.Count == 0)
        {
            checks.Add(new PublicationCheck(
                "no_legs",
                "Il tour non ha nessuna leg volabile: non c'è niente da pubblicare.",
                PublicationSeverity.Blocking));
            return;
        }

        var fuoriCatalogo = legs
            .SelectMany(l => new[] { l.DepIcao, l.ArrIcao })
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Where(icao => !airports.TryGetPosition(icao, out _))
            .ToList();

        if (fuoriCatalogo.Count > 0)
        {
            checks.Add(new PublicationCheck(
                "airports_unknown",
                $"Aeroporti che non sono in catalogo: {string.Join(", ", fuoriCatalogo)}.",
                PublicationSeverity.Blocking));
        }

        var start = tour.StartsOn.ToDateTime(TimeOnly.MinValue);
        var end = tour.EndsOn.ToDateTime(TimeOnly.MaxValue);

        var fuoriPeriodo = legs.Count(l =>
            (l.WindowFrom is { } f && (f < start || f > end))
            || (l.WindowTo is { } t && (t < start || t > end)));

        if (fuoriPeriodo > 0)
        {
            checks.Add(new PublicationCheck(
                "windows_outside",
                $"{fuoriPeriodo} leg hanno una finestra fuori dal periodo del tour: "
                + "nessuno potrebbe volarle.",
                PublicationSeverity.Blocking));
        }

        // §11bis regola 5.
        if (tour.CompletionMode == "distance")
        {
            var senzaDistanza = legs.Count(l => l.DistanceNm is null);
            if (senzaDistanza > 0)
            {
                checks.Add(new PublicationCheck(
                    "distance_missing",
                    $"{senzaDistanza} leg non hanno una distanza, e il tour si completa a miglia.",
                    PublicationSeverity.Blocking));
            }
            else if (tour.RequiredNm is { } richieste && legs.Sum(l => l.DistanceNm ?? 0) < richieste)
            {
                checks.Add(new PublicationCheck(
                    "distance_unreachable",
                    $"Il traguardo è {richieste} NM ma le leg ne offrono "
                    + $"{legs.Sum(l => l.DistanceNm ?? 0):0.#}: nessuno lo raggiungerebbe.",
                    PublicationSeverity.Blocking));
            }
        }

        if (tour.CompletionMode == "any_n" && tour.RequiredLegs > legs.Count)
        {
            checks.Add(new PublicationCheck(
                "required_legs_unreachable",
                $"Ne servono {tour.RequiredLegs} ma il tour ne ha {legs.Count}.",
                PublicationSeverity.Blocking));
        }
    }

    /// <summary>§11bis regole 1, 2 e 3.</summary>
    private async Task CheckSubtoursAsync(
        Tour tour, List<PublicationCheck> checks, CancellationToken cancellationToken)
    {
        if (tour.Kind != TourKinds.Container)
        {
            return;
        }

        var figli = await db.Tours
            .Where(t => t.ParentTourId == tour.Id)
            .ToListAsync(cancellationToken).ConfigureAwait(false);

        if (figli.Count < 2)
        {
            checks.Add(new PublicationCheck(
                "container_too_few",
                $"Un contenitore vuole almeno due subtour, e ne ha {figli.Count}: "
                + "con uno solo è un tour travestito.",
                PublicationSeverity.Blocking));
        }

        if (tour.RequiredSubtours > figli.Count)
        {
            checks.Add(new PublicationCheck(
                "container_unreachable",
                $"Ne chiede {tour.RequiredSubtours} e ne ha {figli.Count}: nessuno lo completerebbe.",
                PublicationSeverity.Blocking));
        }

        foreach (var figlio in figli.Where(f => f.StartsOn < tour.StartsOn || f.EndsOn > tour.EndsOn))
        {
            checks.Add(new PublicationCheck(
                $"subtour_outside_{figlio.Slug}",
                $"Il subtour '{figlio.Slug}' ({figlio.StartsOn}…{figlio.EndsOn}) esce dal periodo "
                + "del padre: sarebbe volabile quando il padre è chiuso.",
                PublicationSeverity.Blocking));
        }
    }

    /// <summary>Il controllo del flusso di §7.1: le rotazioni partono da un hub, e ci tornano.</summary>
    private async Task CheckRotationsAsync(
        Tour tour, List<PublicationCheck> checks, CancellationToken cancellationToken)
    {
        if (!tour.StartAtHub && !tour.ReturnToHub)
        {
            return;
        }

        var hubs = await db.TourHubs
            .Where(h => h.TourId == tour.Id)
            .Select(h => h.Icao)
            .ToListAsync(cancellationToken).ConfigureAwait(false);

        if (hubs.Count == 0)
        {
            checks.Add(new PublicationCheck(
                "hubs_missing",
                "Il tour pretende di partire o tornare in un hub, ma non ne ha dichiarato nessuno.",
                PublicationSeverity.Blocking));
            return;
        }

        var rotazioni = await db.Rotations
            .Where(r => r.TourId == tour.Id)
            .ToListAsync(cancellationToken).ConfigureAwait(false);

        foreach (var rotazione in rotazioni)
        {
            var legs = await db.Legs
                .Where(l => l.RotationId == rotazione.Id && l.IsActive)
                .OrderBy(l => l.SeqInRotation ?? l.LegNo)
                .ToListAsync(cancellationToken).ConfigureAwait(false);

            if (legs.Count == 0)
            {
                continue;
            }

            if (tour.StartAtHub && !hubs.Contains(legs[0].DepIcao, StringComparer.OrdinalIgnoreCase))
            {
                checks.Add(new PublicationCheck(
                    $"rotation_start_{rotazione.Seq}",
                    $"La rotazione {rotazione.Seq} parte da {legs[0].DepIcao}, che non è un hub.",
                    PublicationSeverity.Blocking));
            }

            if (tour.ReturnToHub && !hubs.Contains(legs[^1].ArrIcao, StringComparer.OrdinalIgnoreCase))
            {
                checks.Add(new PublicationCheck(
                    $"rotation_return_{rotazione.Seq}",
                    $"La rotazione {rotazione.Seq} finisce a {legs[^1].ArrIcao}, che non è un hub.",
                    PublicationSeverity.Blocking));
            }
        }
    }

    /// <summary>
    /// §11bis regola 8, l'unica che nessuna macchina può verificare. Qui si
    /// costruisce l'elenco da mettere sotto gli occhi di chi pubblica.
    /// </summary>
    private List<ParameterDeviation> Deviations(Tour tour)
    {
        var d = division.Defaults;
        var deviations = new List<ParameterDeviation>();

        Add("giorni per riportare una leg", d.ReportDeadlineDays, tour.ReportDeadlineDays);
        Add("cosa succede se si sfora", d.ReportDeadlineMode, tour.ReportDeadlineMode);
        Add("tolleranza dopo un reject (minuti)", d.RejectGraceMinutes, tour.RejectGraceMinutes);
        Add("dirottamento permesso", d.AllowDiversion, tour.AllowDiversion);
        Add("ore per ripartire dopo un dirottamento", d.DiversionMaxGapHours, tour.DiversionMaxGapHours);

        if (tour.RetentionMonths is { } mesi)
        {
            deviations.Add(new ParameterDeviation(
                "mesi di conservazione", "regola di divisione",
                mesi.ToString(CultureInfo.InvariantCulture)));
        }

        return deviations;

        void Add<T>(string nome, T predefinito, T valore)
        {
            if (!EqualityComparer<T>.Default.Equals(predefinito, valore))
            {
                deviations.Add(new ParameterDeviation(nome, Format(predefinito), Format(valore)));
            }
        }

        static string Format<T>(T value) => value switch
        {
            bool b => b ? "sì" : "no",
            IFormattable f => f.ToString(null, CultureInfo.InvariantCulture),
            _ => value?.ToString() ?? "—",
        };
    }
}
