using System.Text.Json.Serialization;
using CurrencyWeather.Core.Models;

namespace CurrencyWeather.Core.Clients;

// What the rest of the app needs from a city lookup (lets tests swap in a fake).
public interface IGeocodingClient
{
    Task<CityLocation> FindCityAsync(string cityName, CancellationToken cancellationToken);
}

// Talks to the Open-Meteo geocoding API to turn a city name into coordinates. HTTP + JSON only.
public sealed class GeocodingClient : IGeocodingClient
{
    private const string ServiceName = "city lookup service";
    private readonly JsonApiFetcher _fetcher;

    public GeocodingClient(HttpClient httpClient, TimeSpan? timeout = null)
    {
        // The shared HttpClient comes in through the constructor.
        _fetcher = new JsonApiFetcher(httpClient, timeout);
    }

    // Finds the best match for a city name (count=1 asks for just the top result).
    public async Task<CityLocation> FindCityAsync(string cityName, CancellationToken cancellationToken)
    {
        var name = cityName.Trim();
        var url = $"https://geocoding-api.open-meteo.com/v1/search?name={Uri.EscapeDataString(name)}&count=1";

        var response = await _fetcher.GetJsonAsync<SearchResponse>(url, ServiceName, cancellationToken);

        // When nothing matches, the API leaves out "results" entirely.
        var best = response.Results?.FirstOrDefault()
            ?? throw new ApiException($"City '{name}' was not found. Check the spelling and try again.");

        // A result without coordinates is no use for the weather call.
        if (best.Latitude is not double latitude || best.Longitude is not double longitude)
            throw new ApiException($"The {ServiceName} sent back data in an unexpected format.");

        return new CityLocation(best.Name ?? name, best.Country ?? "", latitude, longitude);
    }

    // The parts of the JSON we care about.
    private sealed class SearchResponse
    {
        [JsonPropertyName("results")] public List<SearchResult>? Results { get; set; }
    }

    private sealed class SearchResult
    {
        [JsonPropertyName("name")] public string? Name { get; set; }
        [JsonPropertyName("country")] public string? Country { get; set; }
        [JsonPropertyName("latitude")] public double? Latitude { get; set; }
        [JsonPropertyName("longitude")] public double? Longitude { get; set; }
    }
}
