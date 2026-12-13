using System.Net;

namespace CurrencyWeather.Core;

// One custom exception for "the API answered, but not in a way we can use".
// The Message is always a friendly sentence that can be shown to the user as-is.
public sealed class ApiException : Exception
{
    // The HTTP status code, when the problem was a bad status code (otherwise null).
    public HttpStatusCode? StatusCode { get; }

    public ApiException(string message, HttpStatusCode? statusCode = null, Exception? innerException = null)
        : base(message, innerException)
    {
        StatusCode = statusCode;
    }
}
