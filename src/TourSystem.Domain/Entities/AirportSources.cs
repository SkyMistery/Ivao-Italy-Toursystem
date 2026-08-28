namespace TourSystem.Domain.Entities;

/// <summary>
/// I due valori che <c>ck_ap_source</c> e <c>ck_rwy_source</c> ammettono. Sono
/// qui perché il vincolo sta nel database: questa classe lo rispecchia.
/// </summary>
public static class AirportSources
{
    /// <summary>La fonte autorevole: è il catalogo contro cui la rete valida.</summary>
    public const string Ivao = "ivao";

    /// <summary>
    /// Il complemento. Su un aeroporto significa che <b>IVAO non lo conosce</b>.
    /// </summary>
    public const string OurAirports = "ourairports";
}
