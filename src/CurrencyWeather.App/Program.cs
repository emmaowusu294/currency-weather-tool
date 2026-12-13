using System.Text;
using CurrencyWeather.App;
using CurrencyWeather.Core.Clients;
using CurrencyWeather.Core.Services;

// Make sure symbols like "°C" print correctly on every console.
Console.OutputEncoding = Encoding.UTF8;

// One HttpClient for the whole app, shared by all clients (creating one per request wastes connections).
using var httpClient = new HttpClient();
httpClient.DefaultRequestHeaders.UserAgent.ParseAdd("CurrencyWeatherTool/1.0");

// Build the clients and services, passing the shared HttpClient in through constructors.
var exchangeRateClient = new ExchangeRateClient(httpClient);
var weatherService = new WeatherService(new GeocodingClient(httpClient), new WeatherClient(httpClient));
var converter = new CurrencyConverter();

// The menu reads from the keyboard and writes to the screen.
var tool = new ToolConsole(new ConsoleLineReader(), Console.Out, exchangeRateClient, converter, weatherService);

// Ctrl+C cancels only the request that is running, then the menu comes back.
Console.CancelKeyPress += (_, e) =>
{
    e.Cancel = true;            // stop .NET from closing the app
    tool.CancelCurrentAction(); // cancel the current network call, if any
};

// Start the menu loop and wait until the user picks Quit.
await tool.RunAsync();
