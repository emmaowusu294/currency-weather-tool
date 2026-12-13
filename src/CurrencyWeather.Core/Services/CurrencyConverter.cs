namespace CurrencyWeather.Core.Services;

// Does the currency maths. Uses decimal, which is exact for money (double is not).
public sealed class CurrencyConverter
{
    // Synchronous on purpose: this is quick in-memory maths with nothing to wait for, so async would add nothing.
    public decimal Convert(decimal amount, decimal rate)
    {
        // Guard against nonsense input even though the console also checks it.
        if (amount <= 0)
            throw new ArgumentOutOfRangeException(nameof(amount), "The amount must be greater than zero.");
        if (rate <= 0)
            throw new ArgumentOutOfRangeException(nameof(rate), "The exchange rate must be greater than zero.");

        // Round to 2 decimal places, with halves rounded away from zero (0.125 -> 0.13), like a till would.
        return Math.Round(amount * rate, 2, MidpointRounding.AwayFromZero);
    }
}
