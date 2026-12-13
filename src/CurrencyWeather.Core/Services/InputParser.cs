using System.Globalization;

namespace CurrencyWeather.Core.Services;

// Checks and cleans up what the user typed. No Console calls here, so it is easy to test.
public static class InputParser
{
    // Synchronous on purpose: parsing a short string is instant, so async would only add noise.
    public static bool TryParseAmount(string? text, out decimal amount, out string error)
    {
        amount = 0;
        error = "";

        // Nothing typed.
        if (string.IsNullOrWhiteSpace(text))
        {
            error = "Please enter an amount, for example 100 or 25.50.";
            return false;
        }

        // InvariantCulture: "." is always the decimal point, "," may group thousands (1,000.50).
        if (!decimal.TryParse(text.Trim(), NumberStyles.Number, CultureInfo.InvariantCulture, out var value))
        {
            error = $"'{text.Trim()}' is not a valid number. Use digits with a '.' for decimals, for example 25.50.";
            return false;
        }

        // Zero or negative money makes no sense to convert.
        if (value <= 0)
        {
            error = "The amount must be greater than zero.";
            return false;
        }

        amount = value;
        return true;
    }

    // A currency code must be exactly 3 letters, e.g. GHS, USD, EUR. Returned in upper case.
    public static bool TryParseCurrencyCode(string? text, out string code, out string error)
    {
        code = (text ?? "").Trim().ToUpperInvariant();
        error = "";

        if (code.Length != 3 || !code.All(char.IsAsciiLetter))
        {
            error = $"'{code}' is not a currency code. Use 3 letters, for example GHS, USD or EUR.";
            return false;
        }

        return true;
    }
}
