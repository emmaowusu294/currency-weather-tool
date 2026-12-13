using System.Globalization;
using System.Text.Json;

namespace CurrencyWeather.Core.Clients;

// Shared helper used by all three clients: sends one GET request with a timeout
// and turns the JSON body into a C# object. Keeps the clients short and consistent.
public sealed class JsonApiFetcher
{
    // Every request gets at most 10 seconds unless a test asks for something shorter.
    public static readonly TimeSpan DefaultTimeout = TimeSpan.FromSeconds(10);

    // JSON options: match property names without caring about upper/lower case.
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    private readonly HttpClient _httpClient;
    private readonly TimeSpan _timeout;

    public JsonApiFetcher(HttpClient httpClient, TimeSpan? timeout = null)
    {
        // The HttpClient is shared by the whole app and passed in, never created here.
        _httpClient = httpClient;
        _timeout = timeout ?? DefaultTimeout;
    }

    // Gets a URL and reads the JSON body as T. serviceName is used in friendly error messages.
    public async Task<T> GetJsonAsync<T>(string url, string serviceName, CancellationToken cancellationToken)
    {
        // A token source that cancels when the user cancels OR when the timeout runs out.
        using var timeoutSource = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutSource.CancelAfter(_timeout);

        try
        {
            // Send the request; the combined token is passed all the way down to HttpClient.
            using var response = await _httpClient.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, timeoutSource.Token);

            // Anything other than 2xx (e.g. 404, 500) becomes a friendly ApiException.
            if (!response.IsSuccessStatusCode)
            {
                var code = (int)response.StatusCode;
                throw new ApiException(
                    $"The {serviceName} returned an error (HTTP {code} {response.ReasonPhrase}). Please try again later.",
                    response.StatusCode);
            }

            // Read and parse the JSON body, still honouring the same token.
            await using var body = await response.Content.ReadAsStreamAsync(timeoutSource.Token);
            var result = await JsonSerializer.DeserializeAsync<T>(body, JsonOptions, timeoutSource.Token);

            // A body of just "null" is not useful either.
            return result ?? throw new ApiException($"The {serviceName} sent back an empty answer.");
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            // The user did not cancel, so the timeout (or HttpClient's own timeout) must have fired.
            var seconds = _timeout.TotalSeconds.ToString("0.##", CultureInfo.InvariantCulture);
            throw new TimeoutException(
                $"The {serviceName} did not answer within {seconds} seconds, so the request timed out.");
        }
        catch (JsonException ex)
        {
            // The body was not valid JSON or did not match the expected shape.
            throw new ApiException($"The {serviceName} sent back data in an unexpected format.", innerException: ex);
        }
        // HttpRequestException (no internet, DNS failure) and user cancellation are left to bubble up,
        // so the caller can show its own message for each.
    }
}
