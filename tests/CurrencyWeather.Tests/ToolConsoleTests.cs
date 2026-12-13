using CurrencyWeather.App;
using CurrencyWeather.Core.Services;
using CurrencyWeather.Tests.Fakes;

namespace CurrencyWeather.Tests;

// Tests for the menu, typing input with StringReader and reading output from StringWriter.
public class ToolConsoleTests
{
    // Builds a ToolConsole wired to fake clients. In these tests, Tamale always fails with "no internet".
    private static (ToolConsole Tool, StringWriter Output, FakeExchangeRateClient Rates) CreateTool(string typedInput)
    {
        var geocoding = new FakeGeocodingClient();
        geocoding.Failures["Tamale"] = new HttpRequestException("No such host is known.");

        var rates = new FakeExchangeRateClient();
        var output = new StringWriter();
        var tool = new ToolConsole(new StringReader(typedInput), output, rates, new CurrencyConverter(),
            new WeatherService(geocoding, new FakeWeatherClient()));

        return (tool, output, rates);
    }

    [Theory]
    // Option 1: currency
    [InlineData("1\n100\nGHS\nUSD\n4\n", "Result: 100 GHS = 8.00 USD")]
    [InlineData("1\n100\nghs\neur\n4\n", "Rate: 1 GHS = 0.075 EUR")]
    [InlineData("1\nabc\n4\n", "Error: 'abc' is not a valid number")]
    [InlineData("1\n-3\n4\n", "Error: The amount must be greater than zero.")]
    [InlineData("1\n100\nGHS\nXYZ\n4\n", "Error: Unknown currency code 'XYZ'.")]
    [InlineData("1\n100\nABC\nUSD\n4\n", "Error: Unknown currency code 'ABC'.")]
    [InlineData("1\n100\nUS\n4\n", "Error: 'US' is not a currency code.")]
    [InlineData("1\n5\nSLO\nUSD\n4\n", "the request timed out")]
    // Option 2: one city
    [InlineData("2\nAccra\n4\n", "Conditions:  Light rain")]
    [InlineData("2\nAtlantis\n4\n", "Error: City 'Atlantis' was not found")]
    // Option 3: Ghanaian cities at once, Tamale fails but the others still show
    [InlineData("3\n4\n", "Kumasi          30.5      70%        12.0  Light rain")]
    [InlineData("3\n4\n", "Tamale     Error: Could not connect to the service.")]
    [InlineData("3\n4\n", "for 4 cities (fetched at the same time)")]
    // Menu handling
    [InlineData("9\n4\n", "Please choose 1, 2, 3 or 4.")]
    [InlineData("", "Goodbye!")] // input runs out: the app ends politely
    public async Task RunAsync_ShowsExpectedOutput_ForTypedInput(string typedInput, string expectedText)
    {
        var (tool, output, _) = CreateTool(typedInput);

        await tool.RunAsync();

        var text = output.ToString();
        Assert.Contains(expectedText, text);
        Assert.DoesNotContain("   at ", text); // never a stack trace
    }

    [Fact]
    public async Task CancelCurrentAction_StopsTheRunningRequest_AndReturnsToTheMenu()
    {
        // "HNG" makes the fake rate client hang until cancelled. After that the user picks 4 (Quit).
        var (tool, output, rates) = CreateTool("1\n5\nHNG\nUSD\n4\n");

        var running = tool.RunAsync();
        await rates.HangStarted.Task.WaitAsync(TimeSpan.FromSeconds(5));

        // This is what the Ctrl+C handler in Program.cs calls.
        tool.CancelCurrentAction();
        await running.WaitAsync(TimeSpan.FromSeconds(5));

        var text = output.ToString();
        Assert.Contains("Cancelled by you (Ctrl+C). Back to the menu.", text);
        Assert.Contains("Goodbye!", text); // the menu came back and Quit worked
    }
}
