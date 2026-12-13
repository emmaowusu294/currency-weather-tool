using CurrencyWeather.Core.Clients;
using CurrencyWeather.Core.Models;

namespace CurrencyWeather.Core.Services;

// Combines the two weather steps: find the city, then get its weather.
public sealed class WeatherService
{
    private readonly IGeocodingClient _geocodingClient;
    private readonly IWeatherClient _weatherClient;

    public WeatherService(IGeocodingClient geocodingClient, IWeatherClient weatherClient)
    {
        _geocodingClient = geocodingClient;
        _weatherClient = weatherClient;
    }

    // One city. Errors are thrown so the caller can show them.
    public async Task<CityWeatherResult> GetWeatherForCityAsync(string city, CancellationToken cancellationToken)
    {
        // Step 1: turn the name into coordinates.
        var location = await _geocodingClient.FindCityAsync(city, cancellationToken);

        // Step 2: get the weather at those coordinates.
        var report = await _weatherClient.GetCurrentWeatherAsync(location.Latitude, location.Longitude, cancellationToken);

        return CityWeatherResult.Success(city, location, report);
    }

    // Several cities at the same time. One failing city does not stop the others.
    public async Task<IReadOnlyList<CityWeatherResult>> GetWeatherForCitiesAsync(
        IEnumerable<string> cities, CancellationToken cancellationToken)
    {
        // Start every city's lookup straight away (no await yet), so they all run at once.
        var tasks = cities.Select(city => GetWeatherOrErrorAsync(city, cancellationToken)).ToList();

        // Wait until all of them are finished. Results come back in the same order as the cities.
        return await Task.WhenAll(tasks);
    }

    // Like GetWeatherForCityAsync, but turns expected errors into a failed result instead of throwing.
    private async Task<CityWeatherResult> GetWeatherOrErrorAsync(string city, CancellationToken cancellationToken)
    {
        try
        {
            return await GetWeatherForCityAsync(city, cancellationToken);
        }
        catch (Exception ex) when (ErrorDescriber.IsExpected(ex))
        {
            // User cancellation is not caught here, so Ctrl+C still stops the whole batch.
            return CityWeatherResult.Failure(city, ErrorDescriber.Describe(ex));
        }
    }
}
