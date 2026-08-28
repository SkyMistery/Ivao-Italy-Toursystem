using TourSystem.Application.Localization;

namespace TourSystem.UnitTests.Localization;

public sealed class SupportedLanguagesTests
{
    [Fact]
    public void LIngleseCeSempre_ancheSeNessunoLoDichiara()
    {
        Assert.Equal(["en"], SupportedLanguages.Normalise(null));
        Assert.Equal(["en"], SupportedLanguages.Normalise([]));
    }

    [Fact]
    public void LIngleseCeSempre_ancheSeLaDivisioneDichiaraSoloAltro()
    {
        var lingue = SupportedLanguages.Normalise(["it", "fr"]);

        // Non si puo' disattivare, ed e' il primo: e' il fallback di ogni contenuto.
        Assert.Equal(["en", "it", "fr"], lingue);
    }

    [Fact]
    public void IDoppioniSpariscono_ancheScrittiConAltroCaso()
    {
        Assert.Equal(["en", "it"], SupportedLanguages.Normalise(["EN", "it", "IT", " it "]));
    }

    [Fact]
    public void UnaLinguaInventataVieneScartata_nonFaFallireLAvvio()
    {
        Assert.Equal(["en", "it"], SupportedLanguages.Normalise(["it", "zz-QQ-nonexiste", ""]));
    }

    [Theory]
    [InlineData("it", "it")]
    [InlineData("IT", "it")]
    [InlineData("it-IT", "it")]     // il browser manda la forma lunga
    [InlineData("de", "en")]        // lingua non attivata: si ricade sull'inglese
    [InlineData("de-CH", "en")]
    [InlineData(null, "en")]
    [InlineData("  ", "en")]
    public void LaLinguaDiUnaPersonaSiRisolveSulleAttive(string? preferita, string attesa)
    {
        var supportate = SupportedLanguages.Normalise(["it"]);

        Assert.Equal(attesa, SupportedLanguages.Resolve(preferita, supportate));
    }
}
