using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace TourSystem.Infrastructure.Ivao;

/// <summary>
/// Il client dell'API IVAO per il lavoro macchina: prende un token con
/// <c>client_credentials</c>, lo tiene finché vale, e lo rinnova da sé.
/// <para>
/// Un solo token per processo, protetto da un semaforo: senza, dieci chiamate
/// concorrenti all'avvio ne chiederebbero dieci, che è il modo più rapido di
/// farsi limitare da un'API che ci ospita gratis.
/// </para>
/// </summary>
public sealed class IvaoApiClient(
    HttpClient http,
    IvaoApiOptions options,
    TimeProvider clock) : IDisposable
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        NumberHandling = JsonNumberHandling.AllowReadingFromString,
    };

    private readonly SemaphoreSlim _tokenLock = new(1, 1);
    private string? _token;
    private DateTimeOffset _expiresAt = DateTimeOffset.MinValue;

    public async Task<T?> GetAsync<T>(string path, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, path);
        request.Headers.Authorization = new AuthenticationHeaderValue(
            "Bearer", await GetTokenAsync(cancellationToken).ConfigureAwait(false));

        using var response = await http.SendAsync(request, cancellationToken).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();

        return await response.Content
            .ReadFromJsonAsync<T>(Json, cancellationToken)
            .ConfigureAwait(false);
    }

    private async Task<string> GetTokenAsync(CancellationToken cancellationToken)
    {
        if (_token is not null && clock.GetUtcNow() < _expiresAt)
        {
            return _token;
        }

        await _tokenLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            // Ricontrollato dentro il lucchetto: chi ha aspettato in coda trova
            // il token già rinnovato da chi è entrato per primo.
            if (_token is not null && clock.GetUtcNow() < _expiresAt)
            {
                return _token;
            }

            using var content = new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["grant_type"] = "client_credentials",
                ["client_id"] = options.ClientId,
                ["client_secret"] = options.ClientSecret,
            });

            using var response = await http
                .PostAsync("/v2/oauth/token", content, cancellationToken)
                .ConfigureAwait(false);
            response.EnsureSuccessStatusCode();

            var token = await response.Content
                .ReadFromJsonAsync<TokenResponse>(Json, cancellationToken)
                .ConfigureAwait(false)
                ?? throw new InvalidOperationException(
                    "L'endpoint token di IVAO ha risposto senza corpo.");

            _token = token.AccessToken;
            _expiresAt = clock.GetUtcNow()
                .AddSeconds(token.ExpiresIn)
                .Subtract(options.TokenRenewalMargin);

            return _token;
        }
        finally
        {
            _tokenLock.Release();
        }
    }

    public void Dispose() => _tokenLock.Dispose();

    private sealed record TokenResponse(
        [property: JsonPropertyName("access_token")] string AccessToken,
        [property: JsonPropertyName("expires_in")] int ExpiresIn);
}
