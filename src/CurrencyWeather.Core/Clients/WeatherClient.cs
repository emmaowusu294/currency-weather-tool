using System.Globalization;
using System.Text.Json.Serialization;
using CurrencyWeather.Core.Models;

namespace CurrencyWeather.Core.Clients;

// What the rest of the app needs from a weather source (lets tests swap in a fake).
public interface IWeatherClient
{
    Task<WeatherReport> GetCurrentWeatherAsync(double latitude, double longitude, CancellationToken cancellationToken);
}

// Talks to the Open-Meteo forecast API for the current weather. HTTP + JSON only.
public sealed class WeatherClient : IWeatherClient
{
    private const string ServiceName = "weather service";
    private readonly JsonApiFetcher _fetcher;

    public WeatherClient(HttpClient httpClient, TimeSpan? timeout = null)
    {
        // The shared HttpClient comes in through the constructor.
        _fetcher = new JsonApiFetcher(httpClient, timeout);
    }

    // Gets temperature, humidity, wind speed and weather code for one point on the map.
    public async Task<WeatherReport> GetCurrentWeatherAsync(double latitude, double longitude, CancellationToken cancellationToken)
    {
        // InvariantCulture makes sure we always write "5.55", never "5,55".
        var lat = latitude.ToString(CultureInfo.InvariantCulture);
        var lon = longitude.ToString(CultureInfo.InvariantCulture);
        var url = $"https://api.open-meteo.com/v1/forecast?latitude={lat}&longitude={lon}" +
                  "&current=temperature_2m,relative_humidity_2m,wind_speed_10m,weather_code";

        var response = await _fetcher.GetJsonAsync<ForecastResponse>(url, ServiceName, cancellationToken);

        // All four values must be there, otherwise the answer is not usable.
        var current = response.Current;
        if (current?.Temperature is not double temperature ||
            current.Humidity is not double humidity ||
            current.WindSpeed is not double windSpeed ||
            current.WeatherCode is not int weatherCode)
        {
            throw new ApiException($"The {ServiceName} sent back data in an unexpected format.");
        }

        return new WeatherReport(temperature, (int)Math.Round(humidity), windSpeed, weatherCode);
    }

    // The parts of the JSON we care about.
    private sealed class ForecastResponse
    {
        [JsonPropertyName("current")] public CurrentValues? Current { get; set; }
    }

    private sealed class CurrentValues
    {
        [JsonPropertyName("temperature_2m")] public double? Temperature { get; set; }
        [JsonPropertyName("relative_humidity_2m")] public double? Humidity { get; set; }
        [JsonPropertyName("wind_speed_10m")] public double? WindSpeed { get; set; }
        [JsonPropertyName("weather_code")] public int? WeatherCode { get; set; }
    }
}
