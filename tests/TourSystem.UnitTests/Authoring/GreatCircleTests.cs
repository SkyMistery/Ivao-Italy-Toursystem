using TourSystem.Application.Authoring;

namespace TourSystem.UnitTests.Authoring;

public sealed class GreatCircleTests
{
    // Coordinate vere, dalla cache aeroporti. I valori attesi sono stati
    // calcolati con un'implementazione indipendente, non con questa.
    private static readonly GeoPoint Lirf = new(41.8002777778, 12.2388888889);
    private static readonly GeoPoint Liml = new(45.4451, 9.27674);
    private static readonly GeoPoint Egll = new(51.470748, -0.459909);
    private static readonly GeoPoint Lime = new(45.6739, 9.7042);
    private static readonly GeoPoint Lflj = new(45.396999, 6.63472);      // Courchevel
    private static readonly GeoPoint Kjfk = new(40.639801, -73.7789);

    [Theory]
    [InlineData(253.9)]
    public void RomaMilano(double atteso) =>
        Assert.Equal(atteso, GreatCircle.DistanceNm(Lirf, Liml), 1);

    [Fact]
    public void DistanzeVereSuTreOrdiniDiGrandezza()
    {
        Assert.Equal(130.1, GreatCircle.DistanceNm(Lime, Lflj), 1);      // corta
        Assert.Equal(779.6, GreatCircle.DistanceNm(Lirf, Egll), 1);      // media
        Assert.Equal(3707.2, GreatCircle.DistanceNm(Lirf, Kjfk), 1);     // oceanica
    }

    [Fact]
    public void LaDistanzaDaSeStessiEZero_senzaScivolareNelNaN()
    {
        // Con la formula ingenua basata sul coseno, qui esce NaN: l'argomento
        // dell'arcocoseno supera 1 per errore di arrotondamento.
        Assert.Equal(0, GreatCircle.DistanceNm(Lirf, Lirf));
        Assert.Equal(0m, GreatCircle.DistanceNmRounded(Egll, Egll));
    }

    [Fact]
    public void EDueAeroportiVicinissimiNonDannoZero()
    {
        // LIRF e Roma Urbe distano una ventina di miglia: se la formula perde
        // cifre sulle distanze corte, e' qui che si vede.
        var urbe = new GeoPoint(41.9519, 12.4989);
        var d = GreatCircle.DistanceNm(Lirf, urbe);

        Assert.InRange(d, 12, 20);
    }

    [Fact]
    public void UnGradoDiLongitudineSullEquatoreEUnMiglioPerMinuto()
    {
        // Definizione storica del miglio nautico: 60 NM per grado.
        Assert.Equal(60.0, GreatCircle.DistanceNm(new GeoPoint(0, 0), new GeoPoint(0, 1)), 0);
    }

    [Fact]
    public void PoloAPolo()
    {
        Assert.Equal(10807.3, GreatCircle.DistanceNm(new GeoPoint(90, 0), new GeoPoint(-90, 0)), 1);
    }

    [Fact]
    public void LaDistanzaNonDipendeDalVerso()
    {
        Assert.Equal(
            GreatCircle.DistanceNm(Lirf, Kjfk),
            GreatCircle.DistanceNm(Kjfk, Lirf),
            6);
    }

    [Fact]
    public void ArrotondataAlDecimo_perche_laColonnaEDecimal71()
    {
        var d = GreatCircle.DistanceNmRounded(Lirf, Liml);

        Assert.Equal(253.9m, d);
        Assert.Equal(1, d.Scale);
    }
}
