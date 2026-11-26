using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Platform.Aggregator.Services;

public sealed class IdentityServerTokenProvider(
    IHttpClientFactory httpClientFactory,
    IConfiguration configuration,
    ILogger<IdentityServerTokenProvider> logger)
{
    private readonly SemaphoreSlim _lock = new(1, 1);
    private string? _accessToken;
    private DateTimeOffset _expiresAt;
    private string? _tokenEndpoint;

    public async Task<string?> GetAccessTokenAsync(CancellationToken ct = default)
    {
        if (_accessToken is not null && _expiresAt > DateTimeOffset.UtcNow.AddSeconds(60))
            return _accessToken;

        await _lock.WaitAsync(ct);
        try
        {
            if (_accessToken is not null && _expiresAt > DateTimeOffset.UtcNow.AddSeconds(60))
                return _accessToken;

            var authority = configuration["IdentityServer:Authority"] ?? "http://localhost:5005";
            var clientId = configuration["IdentityServer:ClientId"] ?? "aggregator_service";
            var clientSecret = configuration["IdentityServer:ClientSecret"] ?? "aggregator_secret";
            var scope = configuration["IdentityServer:Scopes"]
                ?? "enrollments:read catalog:read reviews:read";

            var client = httpClientFactory.CreateClient();
            _tokenEndpoint ??= await ResolveTokenEndpointAsync(client, authority, ct);
            if (_tokenEndpoint is null)
                return null;

            var response = await client.PostAsync(
                _tokenEndpoint,
                new FormUrlEncodedContent(new Dictionary<string, string>
                {
                    ["grant_type"] = "client_credentials",
                    ["client_id"] = clientId,
                    ["client_secret"] = clientSecret,
                    ["scope"] = scope
                }),
                ct);

            if (!response.IsSuccessStatusCode)
            {
                logger.LogWarning(
                    "IdentityServer client credentials request failed with {StatusCode}",
                    response.StatusCode);
                return null;
            }

            var token = await response.Content.ReadFromJsonAsync<TokenResponse>(cancellationToken: ct);
            if (token is null || string.IsNullOrWhiteSpace(token.AccessToken))
                return null;

            _accessToken = token.AccessToken;
            _expiresAt = DateTimeOffset.UtcNow.AddSeconds(token.ExpiresIn);
            return _accessToken;
        }
        catch (Exception exception) when (
            exception is HttpRequestException or JsonException or TaskCanceledException)
        {
            logger.LogWarning(exception, "Cannot obtain an IdentityServer access token");
            return null;
        }
        finally
        {
            _lock.Release();
        }
    }

    private static async Task<string?> ResolveTokenEndpointAsync(
        HttpClient client,
        string authority,
        CancellationToken ct)
    {
        var discoveryUrl = $"{authority.TrimEnd('/')}/.well-known/openid-configuration";
        var document = await client.GetFromJsonAsync<DiscoveryDocument>(discoveryUrl, ct);
        return document?.TokenEndpoint;
    }

    private sealed record TokenResponse(
        [property: JsonPropertyName("access_token")] string AccessToken,
        [property: JsonPropertyName("expires_in")] int ExpiresIn);

    private sealed record DiscoveryDocument(
        [property: JsonPropertyName("token_endpoint")] string TokenEndpoint);
}
