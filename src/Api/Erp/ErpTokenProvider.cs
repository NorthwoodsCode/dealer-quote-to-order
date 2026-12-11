using System.Text.Json.Serialization;

namespace DealerQuoteToOrder.Api.Erp;

/// <summary>Gets and caches the ERP bearer token with the password grant.</summary>
public sealed class ErpTokenProvider(IHttpClientFactory httpClients, ErpOptions options, TimeProvider clock)
{
    /// <summary>Name of the HTTP client used for the token endpoint.</summary>
    public const string ClientName = "erp-token";

    private static readonly TimeSpan RefreshMargin = TimeSpan.FromSeconds(60);

    private readonly SemaphoreSlim gate = new(1, 1);
    private string? token;
    private DateTimeOffset expiresAt;

    /// <summary>Returns a cached token, or fetches one when none exists or it expires within 60 seconds.</summary>
    public async Task<string> GetTokenAsync(CancellationToken cancellationToken)
    {
        await gate.WaitAsync(cancellationToken);
        try
        {
            if (token is null || clock.GetUtcNow() >= expiresAt - RefreshMargin)
            {
                await FetchAsync(cancellationToken);
            }

            return token!;
        }
        finally
        {
            gate.Release();
        }
    }

    /// <summary>Drops the cached token when it is still the rejected one, so the next call fetches a fresh token.</summary>
    public async Task InvalidateAsync(string rejected, CancellationToken cancellationToken)
    {
        await gate.WaitAsync(cancellationToken);
        try
        {
            if (token == rejected)
            {
                token = null;
            }
        }
        finally
        {
            gate.Release();
        }
    }

    private async Task FetchAsync(CancellationToken cancellationToken)
    {
        using HttpClient client = httpClients.CreateClient(ClientName);
        using FormUrlEncodedContent form = new(new Dictionary<string, string>
        {
            ["grant_type"] = "password",
            ["username"] = options.ServiceUser,
            ["password"] = options.ServicePassword,
            ["client_id"] = options.ClientId,
            ["client_secret"] = options.ClientSecret,
        });

        try
        {
            using HttpResponseMessage response = await client.PostAsync(new Uri("/oauth/token", UriKind.Relative), form, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                throw new ErpUnavailableException($"The ERP token endpoint answered {(int)response.StatusCode}.");
            }

            TokenBody body = await response.Content.ReadFromJsonAsync<TokenBody>(cancellationToken)
                ?? throw new ErpUnavailableException("The ERP token endpoint returned an empty body.");
            token = body.AccessToken;
            expiresAt = clock.GetUtcNow().AddSeconds(body.ExpiresIn);
        }
        catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException && !cancellationToken.IsCancellationRequested)
        {
            throw new ErpUnavailableException("The ERP token endpoint is unreachable.", exception);
        }
    }

    private sealed record TokenBody(
        [property: JsonPropertyName("access_token")] string AccessToken,
        [property: JsonPropertyName("expires_in")] int ExpiresIn);
}
