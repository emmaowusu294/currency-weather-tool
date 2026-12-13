using System.Diagnostics;
using System.Net;
using System.Text;

namespace CurrencyWeather.Tests.Fakes;

// Stands in for the real network. HttpClient sends its request here and we decide the answer.
public sealed class FakeHttpMessageHandler : HttpMessageHandler
{
    private readonly Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> _respond;

    public FakeHttpMessageHandler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> respond)
    {
        _respond = respond;
    }

    // Every URL that was requested, so tests can check the client built it correctly.
    public List<Uri> RequestedUrls { get; } = [];

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        RequestedUrls.Add(request.RequestUri!);
        return _respond(request, cancellationToken);
    }

    // Answers with canned JSON and a chosen status code (200 by default).
    public static FakeHttpMessageHandler ReturnsJson(string json, HttpStatusCode status = HttpStatusCode.OK) =>
        new((_, _) => Task.FromResult(new HttpResponseMessage(status)
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json")
        }));

    // Pretends there is no internet (the same exception a DNS failure gives).
    public static FakeHttpMessageHandler ThrowsNetworkError() =>
        new((_, _) => throw new HttpRequestException("No such host is known."));

    // Never answers: waits until the token is cancelled (by the timeout or by the user).
    public static FakeHttpMessageHandler WaitsUntilCancelled() =>
        new(async (_, cancellationToken) =>
        {
            await Task.Delay(Timeout.Infinite, cancellationToken);
            throw new UnreachableException();
        });
}
