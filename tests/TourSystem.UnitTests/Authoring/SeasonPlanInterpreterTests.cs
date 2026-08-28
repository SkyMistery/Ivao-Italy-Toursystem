using TourSystem.Application.Authoring;

namespace TourSystem.UnitTests.Authoring;

/// <summary>
/// L'interprete: quello che decide se un file di stagione si può importare. Le
/// prove più importanti sono quelle sulle regole di §11bis, che il database non
/// può imporre e che, se passano, producono dati coerenti per il database e
/// sbagliati per le persone.
/// </summary>
public sealed class SeasonPlanInterpreterTests
{
    /// <summary>Un catalogo di aeroporti finto: l'interprete non deve vedere un database.</summary>
    private sealed class Catalogo : IAirportLookup
    {
        private readonly Dictionary<string, GeoPoint> _punti = new(StringComparer.OrdinalIgnoreCase)
        {
            ["LIME"] = new(45.6739, 9.7042),
            ["LFLJ"] = new(45.396999, 6.63472),
            ["LIRF"] = new(41.8002777778, 12.2388888889),
            ["LIML"] = new(45.4451, 9.27674),
        };

        public bool TryGetPosition(string icao, out GeoPoint position) =>
            _punti.TryGetValue(icao, out position);
    }

    private static readonly WorkbookLocation Dove = new("Tour", 6);
    private static readonly WorkbookLocation DoveLeg = new("Leg", 6);

    private static SeasonPlanResult Interpreta(
        IEnumerable<TourRow>? tours = null,
        IEnumerable<LegRow>? legs = null,
        IEnumerable<ManoeuvreRow>? manovre = null,
        SeasonSheet? stagione = null)
    {
        var wb = new SeasonWorkbook(
            stagione ?? new SeasonSheet("IT", "2027", "Stagione 2027"),
            tours?.ToList() ?? [],
            legs?.ToList() ?? [],
            [],
            manovre?.ToList() ?? [],
            [],
            []);

        return new SeasonPlanInterpreter(new Catalogo()).Interpret(wb, "IT");
    }

    private static TourRow Tour(
        string slug,
        string? padre = null,
        string? requiredSubtours = null,
        string starts = "2027-01-01",
        string ends = "2027-12-31",
        string? completion = null,
        string? requiredNm = null,
        string? requiredLegs = null,
        string? generation = null,
        string? legOrder = null,
        WorkbookLocation? dove = null) =>
        new(dove ?? Dove, slug, padre, requiredSubtours, "Nome di " + slug, null, starts, ends,
            generation, legOrder, null, null, null, null, completion, requiredLegs, requiredNm,
            null, null, null, null, null, null, null, null, null, null, null, null, null, null,
            null, null, null, null, null, null);

    private static LegRow Leg(
        string tour, string legNo, string dep = "LIME", string arr = "LFLJ",
        string? manovre = null, string? from = null, string? to = null,
        WorkbookLocation? dove = null) =>
        new(dove ?? DoveLeg, tour, legNo, null, null, "Prova", dep, arr, null,
            from, to, null, null, manovre, null);

    // ─── Il caso che funziona ────────────────────────────────────────────────

    [Fact]
    public void UnaStagioneValidaProduceUnPianoConLeDistanzeGiaCalcolate()
    {
        var esito = Interpreta(
            tours: [Tour("dangerous-2027")],
            legs: [Leg("dangerous-2027", "1")]);

        Assert.False(esito.HasErrors, string.Join("\n", esito.Issues));
        Assert.NotNull(esito.Plan);
        Assert.Equal(2027, esito.Plan.Year);

        var leg = Assert.Single(esito.Plan.Legs);
        Assert.Equal(130.1m, leg.DistanceNm);   // nessuno l'ha scritta: e' calcolata
    }

    [Fact]
    public void IProblemiSiRaccolgonoTutti_nonSoloIlPrimo()
    {
        // Chi ha compilato trecento righe ha diritto di sapere tutto in una volta.
        var esito = Interpreta(
            tours: [Tour("a", starts: "non-una-data"), Tour("b", completion: "inventato")],
            legs: [Leg("tour-che-non-esiste", "1")]);

        Assert.True(esito.Issues.Count >= 3, string.Join("\n", esito.Issues));
        Assert.Null(esito.Plan);
    }

    // ─── Le regole di §11bis ─────────────────────────────────────────────────

    [Fact]
    public void UnContenitoreConUnFiglioSoloEUnTourTravestito()
    {
        var esito = Interpreta(tours:
        [
            Tour("lowcost", requiredSubtours: "1"),
            Tour("lowcost-fr", padre: "lowcost"),
        ]);

        Assert.Contains(esito.Issues, i =>
            i.Message.Contains("almeno due", StringComparison.Ordinal));
    }

    [Fact]
    public void UnContenitoreCheChiedePiuFigliDiQuantiNeAbbiaNonSiCompletaMai()
    {
        var esito = Interpreta(tours:
        [
            Tour("lowcost", requiredSubtours: "5"),
            Tour("lowcost-fr", padre: "lowcost"),
            Tour("lowcost-es", padre: "lowcost"),
        ]);

        Assert.Contains(esito.Issues, i =>
            i.Message.Contains("nessuno potrebbe completarlo", StringComparison.Ordinal));
    }

    [Fact]
    public void UnSubtourNonPuoUscireDalPeriodoDelPadre()
    {
        var esito = Interpreta(tours:
        [
            Tour("lowcost", requiredSubtours: "2", starts: "2027-03-01", ends: "2027-06-30"),
            Tour("lowcost-fr", padre: "lowcost", starts: "2027-03-01", ends: "2027-06-30"),
            Tour("lowcost-es", padre: "lowcost", starts: "2027-03-01", ends: "2027-12-31"),
        ]);

        Assert.Contains(esito.Issues, i =>
            i.Message.Contains("esce dal periodo del padre", StringComparison.Ordinal));
    }

    [Fact]
    public void UnTraguardoInMigliaCheLeLegNonRaggiungonoEUnTourImpossibile()
    {
        // §11bis regola 5, nella sua forma piu' cattiva: i dati sono coerenti,
        // il tour esiste, e nessuno lo finira' mai.
        var esito = Interpreta(
            tours: [Tour("distanza", completion: "distance", requiredNm: "5000")],
            legs: [Leg("distanza", "1")]);   // 130 NM in tutto

        Assert.Contains(esito.Issues, i =>
            i.Message.Contains("non si raggiunge nemmeno volandole tutte", StringComparison.Ordinal));
    }

    [Fact]
    public void UnContenitoreNonHaLegProprie()
    {
        var esito = Interpreta(
            tours:
            [
                Tour("lowcost", requiredSubtours: "2"),
                Tour("lowcost-fr", padre: "lowcost"),
                Tour("lowcost-es", padre: "lowcost"),
            ],
            legs: [Leg("lowcost", "1")]);

        Assert.Contains(esito.Issues, i =>
            i.Message.Contains("le leg vanno sui suoi subtour", StringComparison.Ordinal));
    }

    // ─── I vincoli che anche il database imporrebbe ──────────────────────────

    [Fact]
    public void ACompletamentoAMigliaSenzaMigliaNonSiVa()
    {
        var esito = Interpreta(tours: [Tour("t", completion: "distance")]);

        Assert.Contains(esito.Issues, i =>
            i.Message.Contains("non dice quante", StringComparison.Ordinal));
    }

    [Fact]
    public void LeMigliaSuUnTourCheNonSiCompletaAMigliaSonoUnEquivoco()
    {
        var esito = Interpreta(tours: [Tour("t", completion: "all", requiredNm: "500")]);

        Assert.Contains(esito.Issues, i =>
            i.Message.Contains("ma non si completa a miglia", StringComparison.Ordinal));
    }

    [Fact]
    public void UnPoolNonPuoAvereUnOrdine()
    {
        var esito = Interpreta(tours:
            [Tour("pool", generation: "pilot_life", legOrder: "sequential")]);

        Assert.Contains(esito.Issues, i =>
            i.Message.Contains("dev'essere 'free'", StringComparison.Ordinal));
    }

    // ─── Aeroporti, date, manovre ────────────────────────────────────────────

    [Fact]
    public void UnAeroportoFuoriCatalogoSiDiceSubito()
    {
        var esito = Interpreta(
            tours: [Tour("t")],
            legs: [Leg("t", "1", dep: "ZZZZ")]);

        var problema = Assert.Single(esito.Issues, i =>
            i.Message.Contains("non e' in catalogo", StringComparison.Ordinal));
        Assert.Equal("Leg", problema.Where.Sheet);
    }

    [Fact]
    public void UnaFinestraFuoriDalPeriodoDelTourNonSiPuoVolare()
    {
        var esito = Interpreta(
            tours: [Tour("t", starts: "2027-01-01", ends: "2027-01-31")],
            legs: [Leg("t", "1", from: "2027-02-01", to: "2027-02-28")]);

        Assert.Contains(esito.Issues, i =>
            i.Message.Contains("esce dal periodo del tour", StringComparison.Ordinal));
    }

    [Fact]
    public void UnaFinestraTuttaDopoLaFineDelTourNonEVolabileDaNessuno()
    {
        // Il controllo guardava solo "prima dell'inizio" e "dopo la fine",
        // ciascuno sul proprio estremo: una finestra INTERAMENTE successiva
        // passava. Trovato dal test gemello sul form di modifica.
        var esito = Interpreta(
            tours: [Tour("t", starts: "2027-01-01", ends: "2027-01-31")],
            legs: [Leg("t", "1", from: "2027-06-01", to: "2027-06-30")]);

        Assert.Contains(esito.Issues, i =>
            i.Message.Contains("esce dal periodo del tour", StringComparison.Ordinal));
    }

    [Fact]
    public void UnaManovraNonDefinitaNonSiInventa()
    {
        var esito = Interpreta(
            tours: [Tour("t")],
            legs: [Leg("t", "1", manovre: "TGL")]);

        Assert.Contains(esito.Issues, i =>
            i.Message.Contains("non e' definita nel foglio Manovre", StringComparison.Ordinal));
    }

    [Fact]
    public void UnaManovraDefinitaSiRisolveNelTipoCheIlDatabaseAmmette()
    {
        var esito = Interpreta(
            tours: [Tour("t")],
            legs: [Leg("t", "1", manovre: "TGL,TGL")],
            manovre:
            [
                new(new WorkbookLocation("Manovre", 6), "TGL", "touch_and_go", "Touch and go",
                    null, null, null, "1", "warning"),
            ]);

        Assert.False(esito.HasErrors, string.Join("\n", esito.Issues));
        var leg = Assert.Single(esito.Plan!.Legs);

        Assert.Equal(2, leg.Manoeuvres.Count);
        Assert.All(leg.Manoeuvres, m => Assert.Equal("touch_and_go", m.Type));

        // Sono ORDINATE: la sequenza non e' un dettaglio (§7.1.4).
        Assert.Equal([1, 2], leg.Manoeuvres.Select(m => m.Seq));
    }

    [Fact]
    public void UnTipoDiManovraCheIlDatabaseNonConosceSiFermaQui()
    {
        var esito = Interpreta(manovre:
        [
            new(new WorkbookLocation("Manovre", 6), "XX", "loop", "Giro della morte",
                null, null, null, "1", "warning"),
        ]);

        Assert.Contains(esito.Issues, i =>
            i.Message.Contains("tipo di manovra sconosciuto", StringComparison.Ordinal));
    }

    // ─── Numerazione e stagione ──────────────────────────────────────────────

    [Fact]
    public void DueLegConLoStessoNumeroSonoUnErrore()
    {
        var esito = Interpreta(
            tours: [Tour("t")],
            legs: [Leg("t", "1"), Leg("t", "1", dove: new WorkbookLocation("Leg", 7))]);

        Assert.Contains(esito.Issues, i =>
            i.Message.Contains("due leg numero 1", StringComparison.Ordinal));
    }

    [Fact]
    public void UnBucoNellaNumerazioneEUnAvviso_nonUnRifiuto()
    {
        var esito = Interpreta(
            tours: [Tour("t")],
            legs: [Leg("t", "1"), Leg("t", "3", dove: new WorkbookLocation("Leg", 7))]);

        var avviso = Assert.Single(esito.Issues, i =>
            i.Message.Contains("numerazione con buchi", StringComparison.Ordinal));
        Assert.Equal(IssueSeverity.Warning, avviso.Severity);
        Assert.False(esito.HasErrors);
        Assert.NotNull(esito.Plan);
    }

    [Fact]
    public void UnaStagioneDiUnAltraDivisioneNonSiImporta()
    {
        var esito = Interpreta(stagione: new SeasonSheet("CH", "2027", "Saison 2027"));

        Assert.Contains(esito.Issues, i =>
            i.Message.Contains("questa istanza e'", StringComparison.Ordinal));
        Assert.Null(esito.Plan);
    }

    [Fact]
    public void UnTourSenzaLegEUnAvviso_perche_capitaDiPrepararloVuoto()
    {
        var esito = Interpreta(tours: [Tour("vuoto")]);

        var avviso = Assert.Single(esito.Issues, i =>
            i.Message.Contains("non ha nessuna leg", StringComparison.Ordinal));
        Assert.Equal(IssueSeverity.Warning, avviso.Severity);
        Assert.NotNull(esito.Plan);
    }
}
