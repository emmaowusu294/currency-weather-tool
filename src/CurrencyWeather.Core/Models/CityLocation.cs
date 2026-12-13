namespace CurrencyWeather.Core.Models;

// A city found by the geocoding API, with the coordinates needed for the weather call.
public sealed record CityLocation(string Name, string Country, double Latitude, double Longitude);
