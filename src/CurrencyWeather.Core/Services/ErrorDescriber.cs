namespace CurrencyWeather.Core.Services;

// Turns any exception from a network call into one short, friendly sentence.
public static class ErrorDescriber
{
    // True for the problems we expect from network calls (as opposed to bugs in our own code).
    public static bool IsExpected(Exception ex) =>
        ex is ApiException or HttpRequestException or TimeoutException;

    // Picks the message to show the user. Timeout and user cancellation get different wording.
    public static string Describe(Exception ex) => ex switch
    {
        // ApiException and TimeoutException already carry a friendly message.
        ApiException or TimeoutException => ex.Message,
        // No internet, DNS failure, connection refused, etc.
        HttpRequestException => "Could not connect to the service. Please check your internet connection and try again.",
        // Only the user (Ctrl+C) causes this, because timeouts are turned into TimeoutException.
        OperationCanceledException => "Cancelled by you (Ctrl+C).",
        // Anything else is unexpected, but we still show a calm message instead of a stack trace.
        _ => $"Something unexpected went wrong: {ex.Message}"
    };
}
