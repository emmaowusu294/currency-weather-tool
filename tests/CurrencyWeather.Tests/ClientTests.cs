using System.Globalization;
using System.Net;
using CurrencyWeather.Core;
using CurrencyWeather.Core.Clients;
using CurrencyWeather.Core.Services;
using CurrencyWeather.Tests.Fakes;

namespace CurrencyWeather.Tests;

// Tests for the three API clients. All HTTP goes to FakeHttpMessageHandler, never the internet.
public class ClientTests
{
    // Calls one of the three clients by name, so one test can check the same rule for all of them.
    private static Task CallClientAsync(string client, HttpMessageHandler handler, CancellationToken token,
        TimeSpan? timeout = null)
    {
        var http = new HttpClient(handler);
        return client switch
        {
            "rates" => new ExchangeRateClient(http, timeout).GetLatestRatesAsync("GHS", token),
            "geocoding" => new GeocodingClient(http, timeout).FindCityAsync("Accra", token),
            "weather" => new WeatherClient(http, timeout).GetCurrentWeatherAsync(5.55602, -0.1969, token),
            _ => throw new ArgumentException($"Unknown client {client}")
        };
    }

    [Theory]
    [InlineData("USD", "0.083094")]
    [InlineData("NGN", "120.5")]
    [InlineData("usd", "0.083094")] // lower case code still works
    public async Task ExchangeRateClient_ReadsRatesFromValidJson(string currency, string expectedRate)
    {
        var handler = FakeHttpMessageHandler.ReturnsJson(SampleJson.GhsRates);
        var client = new ExchangeRateClient(new HttpClient(handler));

        var rates = await client.GetLatestRatesAsync("ghs", CancellationToken.None);

        Assert.Equal("https://open.er-api.com/v6/latest/GHS", handler.RequestedUrls.Single().ToString());
        Assert.Equal("GHS", rates.BaseCode);
        Assert.True(rates.TryGetRate(currency, out var rate));
        Assert.Equal(decimal.Parse(expectedRate, CultureInfo.InvariantCulture), rate);
        Assert.Equal(DateTimeOffset.FromUnixTimeSeconds(1797120152), rates.LastUpdated);
    }

    [Theory]
    [InlineData("Accra", "name=Accra&count=1")]
    [InlineData("  Cape Coast ", "name=Cape%20Coast&count=1")] // trimmed and URL-encoded
    public async Task GeocodingClient_ReadsCityFromValidJson(string typedName, string expectedQuery)
    {
        var handler = FakeHttpMessageHandler.ReturnsJson(SampleJson.AccraSearch);
        var client = new GeocodingClient(new HttpClient(handler));

        var city = await client.FindCityAsync(typedName, CancellationToken.None);

        Assert.EndsWith(expectedQuery, handler.RequestedUrls.Single().AbsoluteUri);
        Assert.Equal("Accra", city.Name);
        Assert.Equal("Ghana", city.Country);
        Assert.Equal(5.55602, city.Latitude);
        Assert.Equal(-0.1969, city.Longitude);
    }

    [Theory]
    [InlineData(5.55602, -0.1969, "latitude=5.55602&longitude=-0.1969")]
    [InlineData(6.68848, -1.62443, "latitude=6.68848&longitude=-1.62443")]
    public async Task WeatherClient_ReadsCurrentWeatherFromValidJson(double lat, double lon, string expectedQuery)
    {
        var handler = FakeHttpMessageHandler.ReturnsJson(SampleJson.AccraWeather);
        var client = new WeatherClient(new HttpClient(handler));

        var report = await client.GetCurrentWeatherAsync(lat, lon, CancellationToken.None);

        var url = handler.RequestedUrls.Single().ToString();
        Assert.Contains(expectedQuery, url);
        Assert.Contains("current=temperature_2m,relative_humidity_2m,wind_speed_10m,weather_code", url);
        Assert.Equal(31.2, report.TemperatureC);
        Assert.Equal(65, report.HumidityPercent);
        Assert.Equal(13.3, report.WindSpeedKmh);
        Assert.Equal(51, report.WeatherCode);
    }

    [Theory]
    // Bad status codes
    [InlineData("rates", HttpStatusCode.InternalServerError, "{}", "HTTP 500")]
    [InlineData("geocoding", HttpStatusCode.NotFound, "{}", "HTTP 404")]
    [InlineData("geocoding", HttpStatusCode.InternalServerError, "{}", "HTTP 500")]
    [InlineData("weather", HttpStatusCode.NotFound, "{}", "HTTP 404")]
    [InlineData("weather", HttpStatusCode.BadRequest, "{\"error\":true}", "HTTP 400")]
    // Invalid or unexpected JSON with a 200 status
    [InlineData("rates", HttpStatusCode.OK, "this is not json", "unexpected format")]
    [InlineData("rates", HttpStatusCode.OK, "{\"result\":\"success\"}", "unexpected format")]
    [InlineData("geocoding", HttpStatusCode.OK, "{\"results\":\"oops\"}", "unexpected format")]
    [InlineData("weather", HttpStatusCode.OK, "<html>Server busy</html>", "unexpected format")]
    [InlineData("weather", HttpStatusCode.OK, "{\"current\":{\"temperature_2m\":30}}", "unexpected format")]
    public async Task Clients_ThrowFriendlyApiException_ForBadStatusOrBadJson(
        string client, HttpStatusCode status, string body, string expectedText)
    {
        var handler = FakeHttpMessageHandler.ReturnsJson(body, status);

        var ex = await Assert.ThrowsAsync<ApiException>(() => CallClientAsync(client, handler, CancellationToken.None));

        Assert.Contains(expectedText, ex.Message);
    }

    [Theory]
    [InlineData("rates")]
    [InlineData("geocoding")]
    [InlineData("weather")]
    public async Task Clients_LetNetworkFailureThrough_AndItGetsAFriendlyMessage(string client)
    {
        var handler = FakeHttpMessageHandler.ThrowsNetworkError();

        var ex = await Assert.ThrowsAsync<HttpRequestException>(() => CallClientAsync(client, handler, CancellationToken.None));

        Assert.Contains("check your internet connection", ErrorDescriber.Describe(ex));
    }

    [Theory]
    [InlineData("rates")]
    [InlineData("geocoding")]
    [InlineData("weather")]
    public async Task Clients_ThrowTimeoutException_WhenServerIsTooSlow(string client)
    {
        // A tiny timeout so the test is quick; the server never answers.
        var handler = FakeHttpMessageHandler.WaitsUntilCancelled();

        var ex = await Assert.ThrowsAsync<TimeoutException>(
            () => CallClientAsync(client, handler, CancellationToken.None, TimeSpan.FromMilliseconds(100)));

        Assert.Contains("timed out", ErrorDescriber.Describe(ex));
    }

    [Theory]
    [InlineData("rates")]
    [InlineData("geocoding")]
    [InlineData("weather")]
    public async Task Clients_ThrowOperationCanceled_NotTimeout_WhenUserCancels(string client)
    {
        // The user "presses Ctrl+C" after 100 ms, well before the normal 10 second timeout.
        var handler = FakeHttpMessageHandler.WaitsUntilCancelled();
        using var userCancel = new CancellationTokenSource(TimeSpan.FromMilliseconds(100));

        var ex = await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => CallClientAsync(client, handler, userCancel.Token));

        Assert.Equal("Cancelled by you (Ctrl+C).", ErrorDescriber.Describe(ex));
    }

    [Theory]
    [InlineData("{\"generationtime_ms\":0.08}")] // what the real API sends: no "results" at all
    [InlineData("{\"results\":[]}")]
    public async Task GeocodingClient_ThrowsApiException_ForUnknownCity(string body)
    {
        var client = new GeocodingClient(new HttpClient(FakeHttpMessageHandler.ReturnsJson(body)));

        var ex = await Assert.ThrowsAsync<ApiException>(() => client.FindCityAsync("Atlantis", CancellationToken.None));

        Assert.StartsWith("City 'Atlantis' was not found", ex.Message);
    }

    [Theory]
    [InlineData(HttpStatusCode.OK, "{\"result\":\"error\",\"error-type\":\"unsupported-code\"}")] // what the real API sends
    [InlineData(HttpStatusCode.NotFound, "{}")]
    public async Task ExchangeRateClient_ThrowsApiException_ForUnknownCurrency(HttpStatusCode status, string body)
    {
        var client = new ExchangeRateClient(new HttpClient(FakeHttpMessageHandler.ReturnsJson(body, status)));

        var ex = await Assert.ThrowsAsync<ApiException>(() => client.GetLatestRatesAsync("xyz", CancellationToken.None));

        Assert.Equal("Unknown currency code 'XYZ'.", ex.Message);
    }
}
