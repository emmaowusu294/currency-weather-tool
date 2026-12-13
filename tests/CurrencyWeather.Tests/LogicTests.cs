using System.Globalization;
using CurrencyWeather.Core.Services;

namespace CurrencyWeather.Tests;

// Tests for the pure, synchronous logic: maths, parsing and weather code text.
public class LogicTests
{
    // Decimals cannot go in [InlineData], so they are passed as strings and parsed here.
    private static decimal D(string text) => decimal.Parse(text, CultureInfo.InvariantCulture);

    [Theory]
    [InlineData("100", "0.083094", "8.31")]           // normal GHS -> USD
    [InlineData("1", "0.125", "0.13")]                // exactly half a pesewa rounds up
    [InlineData("0.5", "0.125", "0.06")]              // 0.0625 rounds down
    [InlineData("10", "0.005", "0.05")]
    [InlineData("1000000", "13.4567", "13456700.00")] // large amounts stay exact with decimal
    [InlineData("2.5", "1", "2.50")]                  // same currency
    public void CurrencyConverter_MultipliesAndRoundsToTwoDecimals(string amount, string rate, string expected)
    {
        var converter = new CurrencyConverter();

        var result = converter.Convert(D(amount), D(rate));

        Assert.Equal(D(expected), result);
    }

    [Theory]
    [InlineData("100", true, "100")]
    [InlineData("  25.50 ", true, "25.50")]
    [InlineData("1,000.75", true, "1000.75")]
    [InlineData("abc", false, "not a valid number")]
    [InlineData("1.2.3", false, "not a valid number")]
    [InlineData("", false, "Please enter an amount")]
    [InlineData(null, false, "Please enter an amount")]
    [InlineData("0", false, "greater than zero")]
    [InlineData("-5", false, "greater than zero")]
    public void InputParser_AcceptsPositiveNumbers_AndRejectsInvalidAmounts(string? text, bool expectedOk, string expected)
    {
        var ok = InputParser.TryParseAmount(text, out var amount, out var error);

        Assert.Equal(expectedOk, ok);
        if (expectedOk)
            Assert.Equal(D(expected), amount);
        else
            Assert.Contains(expected, error);
    }

    [Theory]
    [InlineData(0, "Clear sky")]
    [InlineData(3, "Overcast")]
    [InlineData(51, "Light drizzle")]
    [InlineData(61, "Light rain")]
    [InlineData(95, "Thunderstorm")]
    [InlineData(999, "Unknown weather (code 999)")]
    public void WeatherCodeDescriber_TurnsCodesIntoPlainWords(int code, string expected)
    {
        Assert.Equal(expected, WeatherCodeDescriber.Describe(code));
    }
}
