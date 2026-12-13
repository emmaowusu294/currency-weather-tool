# Currency and Weather Tool (Ghana)

[![CI](https://github.com/emmaowusu294/currency-weather-tool/actions/workflows/ci.yml/badge.svg)](https://github.com/emmaowusu294/currency-weather-tool/actions/workflows/ci.yml)

A small C# / .NET 10 console app that converts currencies and shows the current weather, with a focus on Ghana.
It calls free public web APIs using `HttpClient` with `async`/`await`, handles network failures politely,
and lets you cancel a slow request with Ctrl+C without closing the app.

## What it does

The app shows a menu that repeats until you choose Quit:

1. **Convert currency** – enter an amount, a "from" currency and a "to" currency (e.g. `100`, `GHS`, `USD`).
   The app shows the exchange rate and the converted amount.
2. **Weather for one city** – enter any city name. The app shows temperature (°C), humidity, wind speed and a
   plain description such as "Light rain".
3. **Weather for Ghanaian cities at once** – fetches Accra, Kumasi, Tamale and Takoradi *at the same time*
   (`Task.WhenAll`), shows a small table and prints how long it took. If one city fails, the others still show,
   with an error line for the one that failed.
4. **Quit**

## APIs used (all free, no API key)

| Purpose | Endpoint |
| --- | --- |
| Exchange rates | `https://open.er-api.com/v6/latest/{BASE}` (e.g. `GHS`) |
| City lookup | `https://geocoding-api.open-meteo.com/v1/search?name={city}&count=1` |
| Current weather | `https://api.open-meteo.com/v1/forecast?latitude=..&longitude=..&current=temperature_2m,relative_humidity_2m,wind_speed_10m,weather_code` |

Each endpoint was called once before writing the client code to confirm the JSON shape. Two details worth knowing:

- For an **unknown currency**, the exchange rate API answers **HTTP 200** (not 404) with
  `{"result":"error","error-type":"unsupported-code"}`. The client checks `result` and treats a 404 the same way, just in case.
- For an **unknown city**, the geocoding API leaves out the `results` field completely (it does not send an empty list).

## How to run

You need the [.NET 10 SDK](https://dotnet.microsoft.com/download).

```bash
dotnet run --project src/CurrencyWeather.App
```

## How to test

```bash
dotnet test
```

The tests never touch the real internet. They use a fake `HttpMessageHandler` that returns canned JSON, a chosen
status code, throws `HttpRequestException`, or waits until it is cancelled. The menu is tested with
`StringReader`/`StringWriter` and fake clients.

CI (GitHub Actions, `.github/workflows/ci.yml`) restores, builds in Release and runs the tests on every push and pull request to `main`.

## Project structure

```
CurrencyWeatherTool.sln
src/
  CurrencyWeather.Core/            Class library, no Console calls
    ApiException.cs                One exception type with a friendly message
    Models/                        ExchangeRates, CityLocation, WeatherReport, CityWeatherResult
    Clients/                       ExchangeRateClient, GeocodingClient, WeatherClient (HTTP + JSON only)
                                   JsonApiFetcher (shared GET + timeout + JSON helper)
    Services/                      CurrencyConverter, WeatherService, WeatherCodeDescriber,
                                   InputParser, ErrorDescriber
  CurrencyWeather.App/             Console program
    Program.cs                     Creates HttpClient and services, wires Ctrl+C, starts the menu
    ToolConsole.cs                 The menu and all input/output (takes TextReader/TextWriter)
    ConsoleLineReader.cs           Keyboard reader that survives Ctrl+C at a prompt
tests/
  CurrencyWeather.Tests/           xUnit tests with fakes (no real internet)
```

### Why it is split this way

- **Core has no Console code.** The clients and services only deal with data, so they can be tested and reused
  (for example in a web app later) without changing them.
- **Clients only do HTTP + JSON.** Each client knows one API. They all use one small helper (`JsonApiFetcher`) so the
  timeout, status code and JSON error handling are written once and behave the same everywhere.
- **Services hold the logic.** `WeatherService` combines "find the city" and "get the weather"; `CurrencyConverter`
  does the maths; `WeatherCodeDescriber` turns codes into words.
- **ToolConsole takes a `TextReader` and `TextWriter`.** In the real app these are the keyboard and screen; in tests
  they are a `StringReader` and `StringWriter`, so the whole menu can be tested without a person typing.
- **Program.cs is tiny.** It only builds the objects and connects them, so there is almost nothing in it that could break.

## How errors, timeouts and Ctrl+C are handled

- **One shared `HttpClient`** is created in `Program.cs` and passed into each client through its constructor.
- **Every network method is `async`, returns a `Task`, and takes a `CancellationToken`** that is passed all the way
  down to `HttpClient.GetAsync` and to reading the JSON.
- **10 second timeout:** for every request, `JsonApiFetcher` creates a `CancellationTokenSource` linked to the user's
  token and calls `CancelAfter(10 seconds)`. If it fires (and the user did *not* cancel), the cancellation is turned
  into a `TimeoutException` with a clear message.
- **Ctrl+C:** `Program.cs` handles `Console.CancelKeyPress`, sets `e.Cancel = true` (so the app does not close) and
  cancels only the current menu action. Each menu action gets its own fresh `CancellationTokenSource`, so an old
  Ctrl+C never affects the next action.
- **Timeout vs. cancel** get different messages: "...did not answer within 10 seconds, so the request timed out."
  versus "Cancelled by you (Ctrl+C). Back to the menu."
- **Friendly messages, never a stack trace**, for:
  - no internet / DNS failure (`HttpRequestException`) – "Could not connect to the service. Please check your internet connection..."
  - non-success status codes (404, 500, ...) – "The weather service returned an error (HTTP 500 ...)."
  - invalid or unexpected JSON – "The ... service sent back data in an unexpected format."
  - unknown city – "City 'X' was not found. Check the spelling and try again."
  - unknown currency code – "Unknown currency code 'XYZ'."
  - invalid amounts (not a number, zero, negative) – checked before any network call.
- The clients throw one custom `ApiException` for bad status codes, bad JSON and not-found cases. `ToolConsole`
  catches everything around each menu action and prints one friendly line, then shows the menu again.

## When async is useful and when it is not

**Async is useful when the program is waiting on something slow outside itself, like the network.**

- **Waiting on network calls.** A web request can take anywhere from 0.1 seconds to "never". With `await`, the
  program is not stuck while it waits, so it can still notice Ctrl+C and cancel the request, and a timeout can stop
  it after 10 seconds. That is why every client method is `async` and takes a `CancellationToken`.
- **Running several requests at once.** Menu option 3 starts the lookups for all four cities first and then waits for
  all of them together with `Task.WhenAll`. The total time is roughly the time of the *slowest* city, not the sum of all
  four. In one real run:
  - Option 2, one city at a time: Accra 1.42 s (first call, includes connection setup), Kumasi 0.37 s,
    Tamale 0.35 s, Takoradi 0.30 s – about **2.4 seconds** in total (about 1.4 s even ignoring the slow first call).
  - Option 3, all four at once: **0.74 s** the first time and **0.44 s** the second time.

**Async is not useful for quick work that happens in memory.**

- **Currency maths** (`CurrencyConverter.Convert`), **weather code lookups** (`WeatherCodeDescriber.Describe`) and
  **parsing input** (`InputParser`) finish in microseconds and never wait for anything. Making them `async` would add
  `Task`s, `await`s and extra complexity with no benefit, so they are plain synchronous methods (each has a one-line
  comment saying so).
- **Simple one-off console steps.** Reading a line the user types is done with a normal `ReadLine()`: nothing else needs
  to happen while the program waits for the user, so there is nothing to gain from making it async.

## Sample session

```
=== Currency and Weather Tool (Ghana) ===
Tip: press Ctrl+C to cancel a request that is taking too long.

1. Convert currency
2. Weather for one city
3. Weather for Ghanaian cities at once
4. Quit
Choose an option: 1
Amount: 100
From currency (e.g. GHS): GHS
To currency (e.g. USD): USD
Getting the latest GHS rates...
Rate: 1 GHS = 0.083095 USD
Result: 100 GHS = 8.31 USD
(Rates last updated 2026-12-13 00:02 UTC)

Choose an option: 2
City name: Kumasi
Looking up the weather in Kumasi...
Weather in Kumasi, Ghana:
  Temperature: 32.3 °C
  Humidity:    40%
  Wind speed:  4.5 km/h
  Conditions:  Partly cloudy
(Took 0.37 seconds)

Choose an option: 3
Fetching weather for Accra, Kumasi, Tamale, Takoradi at the same time...

City       Temp (°C) Humidity Wind (km/h)  Conditions
--------------------------------------------------------------
Accra           31.2      65%        13.3  Light drizzle
Kumasi          32.3      40%         4.5  Partly cloudy
Tamale          35.7      14%        10.7  Overcast
Takoradi        31.0      64%        11.8  Heavy drizzle

Took 0.44 seconds for 4 cities (fetched at the same time).

Choose an option: 4
Goodbye!
```

## Assumptions and known limitations

- **Rounding:** converted amounts are rounded to 2 decimal places with halves rounded *away from zero*
  (0.125 → 0.13), like a shop till. .NET's default would be "banker's rounding" (0.125 → 0.12), which could surprise people.
- **Money uses `decimal`**, not `double`, so amounts like 0.1 are exact.
- **Numbers always use a dot for decimals** (`CultureInfo.InvariantCulture`), whatever the computer's language settings.
  `25.50` and `1,000.75` work; `25,50` is not accepted.
- **Rates are free daily rates**, updated about once a day by the provider. They are fine for estimates, not for real trading.
- **An unknown "to" currency** is detected by checking the list of rates the API sent back for the "from" currency.
- **City lookup takes the top match only** (`count=1`). A name that exists in several countries returns the most
  likely one; the app shows the country so you can tell. Ghanaian cities in option 3 are looked up by name the same way.
- **"Takoradi" is found as "Takoradze, Ghana"** by the geocoding API (its database spelling, correct location in the
  Western Region). The table in option 3 shows the name we asked for.
- **Ctrl+C at a prompt** (while typing) just gives an empty answer and the menu continues. On Windows, `ReadLine`
  returns nothing after Ctrl+C, so `ConsoleLineReader` treats that as an empty line.
- **Each request has its own 10 second timeout.** In option 2 the city lookup and the weather call are two requests, so
  the worst case is about 20 seconds. In option 3 the cities run together, so it is still about 20 seconds at most.
- **Weather values are "current"** as reported by Open-Meteo, which updates them every 15 minutes.
- **No retries or caching**: every menu action calls the APIs again.
- **The `ExchangeRateClient`, `GeocodingClient` and `WeatherClient` each have a small interface** (`IExchangeRateClient`
  etc.) so the menu and `WeatherService` can be tested with fakes.
