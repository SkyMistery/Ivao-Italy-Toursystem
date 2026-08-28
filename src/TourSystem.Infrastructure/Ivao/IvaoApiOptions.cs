namespace TourSystem.Infrastructure.Ivao;

/// <summary>
/// L'accesso macchina all'API IVAO: <c>client_credentials</c>, la stessa
/// applicazione registrata che serve il login (§11.1). Le credenziali NON
/// stanno qui: arrivano da user-secrets in sviluppo e dalle variabili
/// d'ambiente in produzione.
/// </summary>
public sealed class IvaoApiOptions
{
    public const string SectionName = "Ivao";

    public string ApiBaseUrl { get; set; } = "https://api.ivao.aero";

    public string ClientId { get; set; } = string.Empty;
    public string ClientSecret { get; set; } = string.Empty;

    /// <summary>
    /// Di quanto anticipare la scadenza del token. Il token dura mezz'ora:
    /// rinnovarlo un minuto prima evita di scoprirlo scaduto a meta' di un
    /// allineamento lungo.
    /// </summary>
    public TimeSpan TokenRenewalMargin { get; set; } = TimeSpan.FromMinutes(1);
}
