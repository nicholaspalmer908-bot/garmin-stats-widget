using System.Net.Http.Headers;

namespace GarminStats;

public sealed class GarminApiClient : IDisposable
{
    public const string DefaultBaseUrl = "https://personal.connectapi.garmin.com";
    private const string TokenPath = "/personalapitoken-service/personal-api/personal-api-key/token";
    private static readonly TimeSpan DefaultTokenTtl = TimeSpan.FromHours(23);

    private readonly HttpClient _http;
    private readonly string _baseUrl;
    private readonly Func<string?> _readKey;
    private readonly bool _ownsHttp;
    private readonly SemaphoreSlim _tokenLock = new(1, 1);
    private string? _token;
    private DateTimeOffset _tokenExpiresAt;

    public GarminApiClient(
        Func<string?> readKey,
        HttpClient? httpClient = null,
        string? baseUrl = null)
    {
        _readKey = readKey;
        _baseUrl = (baseUrl ?? DefaultBaseUrl).TrimEnd('/');
        _ownsHttp = httpClient is null;
        _http = httpClient ?? new HttpClient { Timeout = TimeSpan.FromSeconds(30) };
    }

    public async Task<string> GetJsonAsync(string path, IReadOnlyDictionary<string, string?>? query = null, CancellationToken cancellationToken = default)
    {
        var url = BuildUrl(path, query);
        using var response = await SendWithRefreshAsync(url, cancellationToken).ConfigureAwait(false);
        var body = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode)
        {
            throw new GarminApiException(
                $"Garmin request failed ({(int)response.StatusCode}) for {path}.",
                (int)response.StatusCode);
        }

        return body;
    }

    public void Dispose()
    {
        if (_ownsHttp)
        {
            _http.Dispose();
        }

        _tokenLock.Dispose();
    }

    private async Task<HttpResponseMessage> SendWithRefreshAsync(string url, CancellationToken cancellationToken)
    {
        var token = await GetAccessTokenAsync(cancellationToken).ConfigureAwait(false);
        var response = await SendAsync(url, token, cancellationToken).ConfigureAwait(false);
        if (response.StatusCode != System.Net.HttpStatusCode.Unauthorized)
        {
            return response;
        }

        response.Dispose();
        _token = null;
        token = await GetAccessTokenAsync(cancellationToken).ConfigureAwait(false);
        return await SendAsync(url, token, cancellationToken).ConfigureAwait(false);
    }

    private async Task<HttpResponseMessage> SendAsync(string url, string token, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        try
        {
            return await _http.SendAsync(request, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            throw new GarminApiException("Could not reach Garmin. Check the network connection.", inner: ex);
        }
    }

    private async Task<string> GetAccessTokenAsync(CancellationToken cancellationToken)
    {
        if (_token is not null && DateTimeOffset.UtcNow < _tokenExpiresAt)
        {
            return _token;
        }

        await _tokenLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (_token is not null && DateTimeOffset.UtcNow < _tokenExpiresAt)
            {
                return _token;
            }

            var key = _readKey();
            if (string.IsNullOrWhiteSpace(key))
            {
                throw new GarminApiException("Add your Garmin Personal API key.");
            }

            using var request = new HttpRequestMessage(HttpMethod.Post, _baseUrl + TokenPath);
            request.Headers.TryAddWithoutValidation("Authorization", "ApiKey " + key);
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("*/*"));

            HttpResponseMessage response;
            try
            {
                response = await _http.SendAsync(request, cancellationToken).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
            {
                throw new GarminApiException("Could not reach Garmin to sign in.", inner: ex);
            }

            using (response)
            {
                var body = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
                if (!response.IsSuccessStatusCode)
                {
                    var refused = (int)response.StatusCode is 401 or 403;
                    throw new GarminApiException(
                        refused
                            ? "Garmin refused the API key. Create a new key and update GARMIN_PERSONAL_API_KEY."
                            : $"Garmin token request failed ({(int)response.StatusCode}).",
                        (int)response.StatusCode);
                }

                _token = GarminParsers.ParseAccessToken(body);
                var expiresIn = GarminParsers.ParseExpiresInSeconds(body);
                _tokenExpiresAt = DateTimeOffset.UtcNow +
                    (expiresIn is > 120 and <= 30 * 24 * 3600
                        ? TimeSpan.FromSeconds(expiresIn.Value - 60)
                        : DefaultTokenTtl);
                return _token;
            }
        }
        finally
        {
            _tokenLock.Release();
        }
    }

    private string BuildUrl(string path, IReadOnlyDictionary<string, string?>? query)
    {
        if (!path.StartsWith('/') || path.Contains("://", StringComparison.Ordinal) || path.Contains("..", StringComparison.Ordinal))
        {
            throw new ArgumentException("API path must be a relative path starting with '/'.", nameof(path));
        }

        if (query is null || query.Count == 0)
        {
            return _baseUrl + path;
        }

        var pairs = query
            .Where(pair => !string.IsNullOrWhiteSpace(pair.Value))
            .Select(pair => $"{Uri.EscapeDataString(pair.Key)}={Uri.EscapeDataString(pair.Value!)}");
        return _baseUrl + path + "?" + string.Join("&", pairs);
    }
}
