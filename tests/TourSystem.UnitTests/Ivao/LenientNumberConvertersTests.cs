using System.Text.Json;
using TourSystem.Infrastructure.Ivao;

namespace TourSystem.UnitTests.Ivao;

/// <summary>
/// La trappola che è costata mezza giornata il 28/08/2026: <b>la stessa
/// richiesta, ripetuta, torna diversa</b>. In una chiamata a
/// <c>/v2/airports/all</c> i campi mancanti sono <c>null</c>, in quella dopo
/// sono <c>""</c> (ADR-049).
/// <para>
/// Era descritta in un ADR e in un commento, e non provata da niente: se un
/// domani qualcuno «semplifica» i convertitori, l'allineamento del catalogo
/// riprende a fallire su un campo che non serviva, e la causa va riscoperta da
/// capo. Questo test la tiene ferma in quindici secondi invece che in mezza
/// giornata.
/// </para>
/// </summary>
public sealed class LenientNumberConvertersTests
{
    private sealed record Campione(int? Intero, double? Reale);

    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNameCaseInsensitive = true,
        Converters = { new LenientInt32Converter(), new LenientDoubleConverter() },
    };

    [Theory]
    // I due volti dello stesso dato mancante, a un'ora di distanza.
    [InlineData("""{"intero":null,"reale":null}""", null, null)]
    [InlineData("""{"intero":"","reale":""}""", null, null)]
    // Il numero, comunque scritto.
    [InlineData("""{"intero":42,"reale":41.5}""", 42, 41.5)]
    [InlineData("""{"intero":"42","reale":"41.5"}""", 42, 41.5)]
    // La virgola decimale non c'e' e non deve arrivare dalla cultura di chi gira.
    [InlineData("""{"intero":"-7","reale":"-0.25"}""", -7, -0.25)]
    // Quello che non si sa leggere diventa null, che e' la verita': non ce l'abbiamo.
    [InlineData("""{"intero":"n/d","reale":"n/d"}""", null, null)]
    [InlineData("""{"intero":true,"reale":[]}""", null, null)]
    [InlineData("""{"intero":"999999999999","reale":"1e400"}""", null, null)]
    public void UnCampoOpzionaleSiLeggeComunqueSiaScritto(
        string json, int? intero, double? reale)
    {
        var letto = JsonSerializer.Deserialize<Campione>(json, Options);

        Assert.NotNull(letto);
        Assert.Equal(intero, letto.Intero);
        Assert.Equal(reale, letto.Reale);
    }

    [Fact]
    public void UnCampoAssenteNonEDiversoDaUnoVuoto()
    {
        var letto = JsonSerializer.Deserialize<Campione>("{}", Options);

        Assert.NotNull(letto);
        Assert.Null(letto.Intero);
        Assert.Null(letto.Reale);
    }

    [Fact]
    public void CioCheSiScriveSiRilegge()
    {
        // Il convertitore ha anche un Write: se scrivesse la stringa vuota invece
        // di null, riscriveremmo noi l'ambiguita' che stiamo assorbendo.
        var json = JsonSerializer.Serialize(new Campione(null, 12.5), Options);

        Assert.Contains("null", json, StringComparison.Ordinal);

        var riletto = JsonSerializer.Deserialize<Campione>(json, Options);
        Assert.Null(riletto!.Intero);
        Assert.Equal(12.5, riletto.Reale);
    }
}
