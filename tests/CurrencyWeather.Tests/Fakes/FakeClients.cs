using CurrencyWeather.Core;
using CurrencyWeather.Core.Clients;
using CurrencyWeather.Core.Models;

namespace CurrencyWeather.Tests.Fakes;

// Fake exchange rate client: knows GHS, plus a few special codes that act out problems.
public sealed class FakeExchangeRateClient : IExchangeRateClient
{
    // Completes when a "HNG" (hang) request starts, so a test knows when to press "Ctrl+C".
    public TaskCompletionSource HangStarted { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public async Task<ExchangeRates> GetLatestRatesAsync(string baseCode, CancellationToken cancellationToken)
    {
        switch (baseCode)
        {
            case "GHS":
                var rates = new Dictionary<string, decimal> { ["GHS"] = 1m, ["USD"] = 0.08m, ["EUR"] = 0.075m };
                return new ExchangeRates("GHS", rates, null);
            case "SLO":
                // Acts like a server that took too long.
                throw new TimeoutException("The exchange rate service did not answer within 10 seconds, so the request timed out.");
            case "HNG":
                // Acts like a request that hangs until the user cancels it.
                HangStarted.SetResult();
                await Task.Delay(Timeout.Infinite, cancellationToken);
                throw new InvalidOperationException("Should have been cancelled.");
            default:
                throw new ApiException($"Unknown currency code '{baseCode}'.");
        }
    }
}

// Fake city lookup: knows the four Ghanaian cities and can be told to fail for some of them.
public sealed class FakeGeocodingClient : IGeocodingClient
{
    private static readonly string[] KnownCities = ["Accra", "Kumasi", "Tamale", "Takoradi"];
    private readonly Lock _lock = new();
    private int _runningNow;

    // City name -> exception to throw for it.
    public Dictionary<string, Exception> Failures { get; } = new(StringComparer.OrdinalIgnoreCase);

    // How long each successful lookup "takes".
    public TimeSpan Delay { get; init; } = TimeSpan.Zero;

    // The highest number of lookups that were running at the same moment.
    public int MaxRunningAtOnce { get; private set; }

    public async Task<CityLocation> FindCityAsync(string cityName, CancellationToken cancellationToken)
    {
        if (Failures.TryGetValue(cityName, out var failure))
            throw failure;

        // Count how many lookups are in progress together.
        lock (_lock)
        {
            _runningNow++;
            MaxRunningAtOnce = Math.Max(MaxRunningAtOnce, _runningNow);
        }

        try
        {
            await Task.Delay(Delay, cancellationToken);
        }
        finally
        {
            lock (_lock) _runningNow--;
        }

        if (!KnownCities.Contains(cityName, StringComparer.OrdinalIgnoreCase))
            throw new ApiException($"City '{cityName}' was not found. Check the spelling and try again.");

        return new CityLocation(cityName, "Ghana", 5.6, -0.2);
    }
}

// Fake weather: always 30.5 °C, 70% humidity, 12 km/h wind and light rain.
public sealed class FakeWeatherClient : IWeatherClient
{
    public Task<WeatherReport> GetCurrentWeatherAsync(double latitude, double longitude, CancellationToken cancellationToken) =>
        Task.FromResult(new WeatherReport(30.5, 70, 12.0, 61));
}
