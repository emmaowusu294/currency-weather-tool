using CurrencyWeather.Core.Services;
using CurrencyWeather.Tests.Fakes;

namespace CurrencyWeather.Tests;

// Tests for looking up several cities at once.
public class WeatherServiceTests
{
    [Fact]
    public async Task GetWeatherForCitiesAsync_RunsCitiesTogether_AndOneFailureDoesNotStopTheOthers()
    {
        // Tamale fails with "no internet"; the other three take 100 ms each.
        var geocoding = new FakeGeocodingClient { Delay = TimeSpan.FromMilliseconds(100) };
        geocoding.Failures["Tamale"] = new HttpRequestException("No such host is known.");
        var service = new WeatherService(geocoding, new FakeWeatherClient());

        var results = await service.GetWeatherForCitiesAsync(
            ["Accra", "Kumasi", "Tamale", "Takoradi"], CancellationToken.None);

        // Results keep the same order as the input.
        Assert.Equal(["Accra", "Kumasi", "Tamale", "Takoradi"], results.Select(r => r.City));

        // The three working cities have reports.
        Assert.All(results.Where(r => r.City != "Tamale"), r => Assert.True(r.IsSuccess));

        // Tamale has a friendly error and no report.
        var tamale = results.Single(r => r.City == "Tamale");
        Assert.False(tamale.IsSuccess);
        Assert.Null(tamale.Report);
        Assert.Contains("check your internet connection", tamale.ErrorMessage);

        // All three working lookups were in progress at the same moment (Task.WhenAll, not one by one).
        Assert.Equal(3, geocoding.MaxRunningAtOnce);
    }
}
