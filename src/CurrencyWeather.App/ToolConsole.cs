using System.Diagnostics;
using System.Globalization;
using CurrencyWeather.Core.Clients;
using CurrencyWeather.Core.Models;
using CurrencyWeather.Core.Services;

namespace CurrencyWeather.App;

// The menu and all input/output. Takes a TextReader and TextWriter so tests can use StringReader/StringWriter.
public sealed class ToolConsole
{
    // The four Ghanaian cities used by menu option 3.
    private static readonly string[] GhanaCities = ["Accra", "Kumasi", "Tamale", "Takoradi"];

    // Short way to format numbers the same way on every computer ("31.2", never "31,2").
    private static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;

    private readonly TextReader _input;
    private readonly TextWriter _output;
    private readonly IExchangeRateClient _exchangeRateClient;
    private readonly CurrencyConverter _converter;
    private readonly WeatherService _weatherService;

    // The cancel source for the menu action that is running right now (null when at the menu).
    private CancellationTokenSource? _currentAction;
    private readonly Lock _currentActionLock = new();

    public ToolConsole(TextReader input, TextWriter output, IExchangeRateClient exchangeRateClient,
        CurrencyConverter converter, WeatherService weatherService)
    {
        _input = input;
        _output = output;
        _exchangeRateClient = exchangeRateClient;
        _converter = converter;
        _weatherService = weatherService;
    }

    // Shows the menu again and again until the user picks Quit (or input runs out).
    public async Task RunAsync()
    {
        _output.WriteLine("=== Currency and Weather Tool (Ghana) ===");
        _output.WriteLine("Tip: press Ctrl+C to cancel a request that is taking too long.");

        while (true)
        {
            ShowMenu();
            var choice = _input.ReadLine();

            // No more input (e.g. end of a test script or piped file): leave politely.
            if (choice is null)
            {
                _output.WriteLine("Goodbye!");
                return;
            }

            switch (choice.Trim())
            {
                case "1":
                    await RunActionAsync(ConvertCurrencyAsync);
                    break;
                case "2":
                    await RunActionAsync(ShowCityWeatherAsync);
                    break;
                case "3":
                    await RunActionAsync(ShowGhanaWeatherAsync);
                    break;
                case "4":
                    _output.WriteLine("Goodbye!");
                    return;
                default:
                    _output.WriteLine("Please choose 1, 2, 3 or 4.");
                    break;
            }
        }
    }

    // Called from the Ctrl+C handler (on another thread): cancels the running action, if any.
    public void CancelCurrentAction()
    {
        lock (_currentActionLock)
        {
            _currentAction?.Cancel();
        }
    }

    private void ShowMenu()
    {
        _output.WriteLine();
        _output.WriteLine("1. Convert currency");
        _output.WriteLine("2. Weather for one city");
        _output.WriteLine("3. Weather for Ghanaian cities at once");
        _output.WriteLine("4. Quit");
        _output.Write("Choose an option: ");
    }

    // Runs one menu action with its own fresh CancellationTokenSource and catches every error.
    private async Task RunActionAsync(Func<CancellationToken, Task> action)
    {
        // A new token source for each action, so an old Ctrl+C never affects the next one.
        using var cancelSource = new CancellationTokenSource();
        lock (_currentActionLock)
        {
            _currentAction = cancelSource;
        }

        try
        {
            await action(cancelSource.Token);
        }
        catch (OperationCanceledException) when (cancelSource.IsCancellationRequested)
        {
            // The user pressed Ctrl+C.
            _output.WriteLine();
            _output.WriteLine("Cancelled by you (Ctrl+C). Back to the menu.");
        }
        catch (Exception ex)
        {
            // Network problems, bad answers, timeouts: show one friendly line, never a stack trace.
            _output.WriteLine();
            _output.WriteLine($"Error: {ErrorDescriber.Describe(ex)}");
        }
        finally
        {
            // Back at the menu: nothing left to cancel.
            lock (_currentActionLock)
            {
                _currentAction = null;
            }
        }
    }

    // Menu option 1: ask for amount and currencies, then show the rate and the result.
    private async Task ConvertCurrencyAsync(CancellationToken cancellationToken)
    {
        _output.Write("Amount: ");
        if (!InputParser.TryParseAmount(_input.ReadLine(), out var amount, out var amountError))
        {
            _output.WriteLine($"Error: {amountError}");
            return;
        }

        _output.Write("From currency (e.g. GHS): ");
        if (!InputParser.TryParseCurrencyCode(_input.ReadLine(), out var fromCode, out var fromError))
        {
            _output.WriteLine($"Error: {fromError}");
            return;
        }

        _output.Write("To currency (e.g. USD): ");
        if (!InputParser.TryParseCurrencyCode(_input.ReadLine(), out var toCode, out var toError))
        {
            _output.WriteLine($"Error: {toError}");
            return;
        }

        _output.WriteLine($"Getting the latest {fromCode} rates...");
        var rates = await _exchangeRateClient.GetLatestRatesAsync(fromCode, cancellationToken);

        // The target code must be in the list the API sent back.
        if (!rates.TryGetRate(toCode, out var rate))
        {
            _output.WriteLine($"Error: Unknown currency code '{toCode}'.");
            return;
        }

        // The maths itself is synchronous (see CurrencyConverter).
        var result = _converter.Convert(amount, rate);

        _output.WriteLine(string.Create(Invariant, $"Rate: 1 {fromCode} = {rate:0.######} {toCode}"));
        _output.WriteLine(string.Create(Invariant, $"Result: {amount} {fromCode} = {result:#,0.00} {toCode}"));
        if (rates.LastUpdated is DateTimeOffset updated)
            _output.WriteLine(string.Create(Invariant, $"(Rates last updated {updated:yyyy-MM-dd HH:mm} UTC)"));
    }

    // Menu option 2: weather for any one city the user types.
    private async Task ShowCityWeatherAsync(CancellationToken cancellationToken)
    {
        _output.Write("City name: ");
        var city = (_input.ReadLine() ?? "").Trim();
        if (city.Length == 0)
        {
            _output.WriteLine("Error: Please type a city name.");
            return;
        }

        _output.WriteLine($"Looking up the weather in {city}...");
        var stopwatch = Stopwatch.StartNew();
        var result = await _weatherService.GetWeatherForCityAsync(city, cancellationToken);
        stopwatch.Stop();

        // GetWeatherForCityAsync throws on failure, so here we always have a location and report.
        var location = result.Location!;
        var report = result.Report!;
        var place = location.Country.Length > 0 ? $"{location.Name}, {location.Country}" : location.Name;

        _output.WriteLine($"Weather in {place}:");
        _output.WriteLine(string.Create(Invariant, $"  Temperature: {report.TemperatureC:0.0} °C"));
        _output.WriteLine(string.Create(Invariant, $"  Humidity:    {report.HumidityPercent}%"));
        _output.WriteLine(string.Create(Invariant, $"  Wind speed:  {report.WindSpeedKmh:0.0} km/h"));
        _output.WriteLine($"  Conditions:  {WeatherCodeDescriber.Describe(report.WeatherCode)}");
        _output.WriteLine(string.Create(Invariant, $"(Took {stopwatch.Elapsed.TotalSeconds:0.00} seconds)"));
    }

    // Menu option 3: all Ghanaian cities at the same time, shown as a small table.
    private async Task ShowGhanaWeatherAsync(CancellationToken cancellationToken)
    {
        _output.WriteLine($"Fetching weather for {string.Join(", ", GhanaCities)} at the same time...");

        var stopwatch = Stopwatch.StartNew();
        var results = await _weatherService.GetWeatherForCitiesAsync(GhanaCities, cancellationToken);
        stopwatch.Stop();

        _output.WriteLine();
        _output.WriteLine($"{"City",-10} {"Temp (°C)",9} {"Humidity",8} {"Wind (km/h)",11}  Conditions");
        _output.WriteLine(new string('-', 62));
        foreach (var result in results)
            _output.WriteLine(FormatTableRow(result));

        _output.WriteLine();
        _output.WriteLine(string.Create(Invariant,
            $"Took {stopwatch.Elapsed.TotalSeconds:0.00} seconds for {results.Count} cities (fetched at the same time)."));
    }

    // One line of the table: either the weather values or an error for that city.
    private static string FormatTableRow(CityWeatherResult result)
    {
        if (result.Report is not WeatherReport report)
            return $"{result.City,-10} Error: {result.ErrorMessage}";

        var description = WeatherCodeDescriber.Describe(report.WeatherCode);
        return string.Create(Invariant,
            $"{result.City,-10} {report.TemperatureC,9:0.0} {report.HumidityPercent + "%",8} {report.WindSpeedKmh,11:0.0}  {description}");
    }
}
