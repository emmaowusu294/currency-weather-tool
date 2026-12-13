namespace CurrencyWeather.Core.Models;

// The current weather at one place, as returned by Open-Meteo.
public sealed record WeatherReport(double TemperatureC, int HumidityPercent, double WindSpeedKmh, int WeatherCode);
