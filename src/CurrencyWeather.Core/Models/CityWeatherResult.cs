namespace CurrencyWeather.Core.Models;

// The outcome for one city: either a weather report or an error message, never both.
public sealed record CityWeatherResult(string City, CityLocation? Location, WeatherReport? Report, string? ErrorMessage)
{
    // True when we got a report for this city.
    public bool IsSuccess => Report is not null;

    // Builds a successful result.
    public static CityWeatherResult Success(string city, CityLocation location, WeatherReport report) =>
        new(city, location, report, null);

    // Builds a failed result that carries a friendly error message.
    public static CityWeatherResult Failure(string city, string errorMessage) =>
        new(city, null, null, errorMessage);
}
