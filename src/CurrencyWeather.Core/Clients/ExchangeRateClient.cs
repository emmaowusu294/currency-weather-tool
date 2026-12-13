using System.Net;
using System.Text.Json.Serialization;
using CurrencyWeather.Core.Models;

namespace CurrencyWeather.Core.Clients;

// What the rest of the app needs from an exchange rate source (lets tests swap in a fake).
public interface IExchangeRateClient
{
    Task<ExchangeRates> GetLatestRatesAsync(string baseCode, CancellationToken cancellationToken);
}

// Talks to https://open.er-api.com (free, no API key). HTTP + JSON only.
public sealed class ExchangeRateClient : IExchangeRateClient
{
    private const string ServiceName = "exchange rate service";
    private readonly JsonApiFetcher _fetcher;

    public ExchangeRateClient(HttpClient httpClient, TimeSpan? timeout = null)
    {
        // The shared HttpClient comes in through the constructor.
        _fetcher = new JsonApiFetcher(httpClient, timeout);
    }

    // Gets the latest rates where 1 unit of baseCode is the starting point.
    public async Task<ExchangeRates> GetLatestRatesAsync(string baseCode, CancellationToken cancellationToken)
    {
        var code = baseCode.Trim().ToUpperInvariant();
        var url = $"https://open.er-api.com/v6/latest/{Uri.EscapeDataString(code)}";

        RatesResponse response;
        try
        {
            response = await _fetcher.GetJsonAsync<RatesResponse>(url, ServiceName, cancellationToken);
        }
        catch (ApiException ex) when (ex.StatusCode == HttpStatusCode.NotFound)
        {
            // A 404 here means the service does not know this base currency.
            throw new ApiException($"Unknown currency code '{code}'.", ex.StatusCode, ex);
        }

        // The API answers HTTP 200 with result = "error" for unknown codes.
        if (response.Result == "error")
        {
            if (response.ErrorType == "unsupported-code")
                throw new ApiException($"Unknown currency code '{code}'.");

            throw new ApiException($"The {ServiceName} reported a problem: {response.ErrorType ?? "unknown error"}.");
        }

        // Anything other than "success" with a list of rates is unexpected.
        if (response.Result != "success" || response.Rates is null || response.Rates.Count == 0)
            throw new ApiException($"The {ServiceName} sent back data in an unexpected format.");

        // Convert the Unix timestamp (seconds) into a date, if it was sent.
        DateTimeOffset? lastUpdated = response.TimeLastUpdateUnix is long seconds
            ? DateTimeOffset.FromUnixTimeSeconds(seconds)
            : null;

        return new ExchangeRates(response.BaseCode ?? code, response.Rates, lastUpdated);
    }

    // The parts of the JSON we care about. Extra fields are ignored.
    private sealed class RatesResponse
    {
        [JsonPropertyName("result")] public string? Result { get; set; }
        [JsonPropertyName("error-type")] public string? ErrorType { get; set; }
        [JsonPropertyName("base_code")] public string? BaseCode { get; set; }
        [JsonPropertyName("time_last_update_unix")] public long? TimeLastUpdateUnix { get; set; }
        [JsonPropertyName("rates")] public Dictionary<string, decimal>? Rates { get; set; }
    }
}
