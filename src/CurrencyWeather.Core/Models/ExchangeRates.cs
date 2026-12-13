namespace CurrencyWeather.Core.Models;

// The latest exchange rates for one base currency, e.g. 1 GHS = 0.083 USD.
public sealed record ExchangeRates(string BaseCode, IReadOnlyDictionary<string, decimal> Rates, DateTimeOffset? LastUpdated)
{
    // Looks up the rate for a target currency; returns false if the code is not in the list.
    public bool TryGetRate(string currencyCode, out decimal rate)
    {
        return Rates.TryGetValue(currencyCode.ToUpperInvariant(), out rate);
    }
}
