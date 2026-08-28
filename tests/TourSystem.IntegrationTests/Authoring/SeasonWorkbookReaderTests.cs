using ClosedXML.Excel;
using TourSystem.Infrastructure.Authoring;

namespace TourSystem.IntegrationTests.Authoring;

/// <summary>
/// Il lettore del file di stagione, provato sul <b>modello vero</b> del
/// repository e su fogli costruiti apposta per i modi in cui la gente rompe i
/// fogli di calcolo.
/// </summary>
public sealed class SeasonWorkbookReaderTests
{
    /// <summary>Il modello vero, quello che i tour manager riceveranno.</summary>
    private static FileStream ApriModello()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "IvaoTourSystem.slnx")))
        {
            dir = dir.Parent;
        }

        Assert.NotNull(dir);
        return File.OpenRead(Path.Combine(dir.FullName, "authoring", "Stagione_2027_modello.xlsx"));
    }

    [Fact]
    public void IlModelloDelRepositorySiLeggeSenzaUnSoloProblema()
    {
        using var stream = ApriModello();

        var wb = SeasonWorkbookReader.Read(stream);

        Assert.True(wb.IsReadable,
            "Il modello di authoring non e' leggibile:\n  "
            + string.Join("\n  ", wb.Issues.Select(i => i.ToString())));

        Assert.Equal("IT", wb.Season?.DivisionCode);
        Assert.Equal("2027", wb.Season?.Year);

        // Il modello è vuoto: le uniche righe sono gli esempi, marcati con '#',
        // e vanno saltate. Se qui comparisse un tour, l'importazione creerebbe
        // il tour di esempio in produzione.
        Assert.Empty(wb.Tours);
        Assert.Empty(wb.Legs);
        Assert.Empty(wb.Manoeuvres);
    }

    [Fact]
    public void LeColonneSiTrovanoPerNome_ancheSeQualcunoLeSposta()
    {
        using var stream = Foglio(
            ordine: ["arr_icao", "tour_slug", "leg_no", "dep_icao"],
            righe:
            [
                new()
                {
                    ["tour_slug"] = "dangerous-2027", ["leg_no"] = "1",
                    ["dep_icao"] = "LIME", ["arr_icao"] = "LFLJ",
                },
            ]);

        var leg = Assert.Single(SeasonWorkbookReader.Read(stream).Legs);

        Assert.Equal("dangerous-2027", leg.TourSlug);
        Assert.Equal("LIME", leg.DepIcao);
        Assert.Equal("LFLJ", leg.ArrIcao);
    }

    [Fact]
    public void UnaRigaInseritaInCimaNonRompeNulla()
    {
        using var stream = Foglio(
            ordine: [],
            righe:
            [
                new() { ["tour_slug"] = "dangerous-2027", ["leg_no"] = "1", ["dep_icao"] = "LIME" },
            ],
            righeSopra: 6);   // qualcuno ha inserito appunti in cima

        var leg = Assert.Single(SeasonWorkbookReader.Read(stream).Legs);

        Assert.Equal("LIME", leg.DepIcao);
        // Sei righe di appunti, intestazione alla 7, primo dato alla 8: e'
        // l'indirizzo vero, quello che comparira' nel messaggio d'errore.
        Assert.Equal(8, leg.Where.Row);
        Assert.Equal("Leg", leg.Where.Sheet);
    }

    [Fact]
    public void LeRigheDiEsempioELeRigheVuoteSiSaltano()
    {
        using var stream = Foglio(
            ordine: [],
            righe:
            [
                new() { ["tour_slug"] = "#dangerous-2027", ["dep_icao"] = "LIME" },   // esempio
                new(),                                                                // riga vuota
                new() { ["tour_slug"] = "cargo-2027", ["dep_icao"] = "LIMC" },
            ]);

        var leg = Assert.Single(SeasonWorkbookReader.Read(stream).Legs);
        Assert.Equal("cargo-2027", leg.TourSlug);
    }

    [Fact]
    public void UnaColonnaMancanteSiDiceConIlFoglioELaRiga()
    {
        using var stream = Foglio(
            ordine: [],
            righe: [new() { ["tour_slug"] = "dangerous-2027", ["dep_icao"] = "LIME" }],
            intestazioniDaTogliere: ["arr_icao"]);

        var wb = SeasonWorkbookReader.Read(stream);

        var problema = Assert.Single(wb.Issues, i => i.Message.Contains("arr_icao", StringComparison.Ordinal));
        Assert.Equal("Leg", problema.Where.Sheet);
        Assert.Equal(4, problema.Where.Row);

        // E non si prova comunque a leggere: righe lette a meta' sono peggio.
        Assert.Empty(wb.Legs);
    }

    [Fact]
    public void UnaDataDiventaIso_perche01Su02NonSignificaLoStessoOvunque()
    {
        using var stream = Foglio(
            ordine: [],
            righe:
            [
                new()
                {
                    ["tour_slug"] = "dangerous-2027",
                    ["window_from"] = new DateTime(2027, 2, 1, 0, 0, 0, DateTimeKind.Utc),
                },
            ]);

        var leg = Assert.Single(SeasonWorkbookReader.Read(stream).Legs);

        Assert.Equal("2027-02-01", leg.WindowFrom);
    }

    [Fact]
    public void SenzaIlFoglioLegLoDice()
    {
        using var vuoto = new MemoryStream();
        using (var wb = new XLWorkbook())
        {
            wb.AddWorksheet("Stagione");
            wb.SaveAs(vuoto);
        }

        vuoto.Position = 0;
        var letto = SeasonWorkbookReader.Read(vuoto);

        Assert.False(letto.IsReadable);
        Assert.Contains(letto.Issues, i => i.Where.Sheet == "Leg");
        Assert.Contains(letto.Issues, i => i.Where.Sheet == "Tour");

        // I fogli facoltativi che mancano NON sono un problema.
        Assert.DoesNotContain(letto.Issues, i => i.Where.Sheet is "Rotazioni" or "Manovre" or "Regole");
    }

    /// <summary>
    /// Costruisce un foglio 'Leg' completo di tutte le intestazioni — il lettore
    /// rifiuta i fogli incompleti, ed e' giusto — con l'ordine che si vuole e
    /// l'intestazione alla riga che serve.
    /// </summary>
    private static MemoryStream Foglio(
        string[] ordine,
        Dictionary<string, object?>[] righe,
        int righeSopra = 3,
        string[]? intestazioniDaTogliere = null)
    {
        string[] tutte =
        [
            "tour_slug", "leg_no", "rotation_code", "seq_in_rotation", "title",
            "dep_icao", "arr_icao", "prescribed_route", "window_from", "window_to",
            "points", "aircraft", "manoeuvres", "notes",
        ];

        var colonne = ordine
            .Concat(tutte.Except(ordine, StringComparer.Ordinal))
            .Except(intestazioniDaTogliere ?? [], StringComparer.Ordinal)
            .ToArray();

        var stream = new MemoryStream();

        using (var wb = new XLWorkbook())
        {
            var ws = wb.AddWorksheet("Leg");
            var header = righeSopra + 1;

            for (var c = 0; c < colonne.Length; c++)
            {
                ws.Cell(header, c + 1).Value = colonne[c];
            }

            for (var r = 0; r < righe.Length; r++)
            {
                foreach (var (nome, valore) in righe[r])
                {
                    var c = Array.IndexOf(colonne, nome);
                    if (c < 0 || valore is null)
                    {
                        continue;
                    }

                    var cell = ws.Cell(header + 1 + r, c + 1);
                    if (valore is DateTime data)
                    {
                        cell.Value = data;
                    }
                    else
                    {
                        cell.Value = (string)valore;
                    }
                }
            }

            wb.AddWorksheet("Tour").Cell(1, 1).Value = "tour_slug";
            wb.SaveAs(stream);
        }

        stream.Position = 0;
        return stream;
    }
}
