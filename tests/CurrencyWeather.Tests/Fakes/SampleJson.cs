namespace CurrencyWeather.Tests.Fakes;

// Real-looking API answers, trimmed copies of what the live APIs returned.
public static class SampleJson
{
    // open.er-api.com/v6/latest/GHS
    public const string GhsRates = """
        {"result":"success","base_code":"GHS","time_last_update_unix":1797120152,
         "rates":{"GHS":1,"USD":0.083094,"EUR":0.071225,"NGN":120.5}}
        """;

    // geocoding-api.open-meteo.com/v1/search?name=Accra&count=1
    public const string AccraSearch = """
        {"results":[{"id":2306104,"name":"Accra","latitude":5.55602,"longitude":-0.1969,
         "country_code":"GH","country":"Ghana"}],"generationtime_ms":0.08}
        """;

    // api.open-meteo.com/v1/forecast?...&current=...
    public const string AccraWeather = """
        {"latitude":5.5887523,"longitude":-0.22406006,
         "current_units":{"temperature_2m":"°C","relative_humidity_2m":"%","wind_speed_10m":"km/h","weather_code":"wmo code"},
         "current":{"time":"2026-12-13T14:00","interval":900,"temperature_2m":31.2,"relative_humidity_2m":65,
                    "wind_speed_10m":13.3,"weather_code":51}}
        """;
}
