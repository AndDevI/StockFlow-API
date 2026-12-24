using System.Collections.Concurrent;
using System.Net;

namespace StockFlow.IntegrationTests.Support;

internal sealed class StubAddressProvider : HttpMessageHandler
{
    private readonly ConcurrentQueue<Uri?> _requestedUris = new();

    public IReadOnlyCollection<Uri?> RequestedUris => _requestedUris;

    public Func<CancellationToken, Task<HttpResponseMessage>> Respond { get; set; } = RefuseAsync;

    public void Returns(HttpStatusCode statusCode, string body) =>
        Respond = _ => Task.FromResult(new HttpResponseMessage(statusCode) { Content = new StringContent(body) });

    public void NeverResponds() =>
        Respond = async cancellationToken =>
        {
            await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);

            throw new InvalidOperationException("A espera infinita terminou sem cancelamento.");
        };

    public void Reset()
    {
        Respond = RefuseAsync;
        _requestedUris.Clear();
    }

    protected override Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        _requestedUris.Enqueue(request.RequestUri);

        return Respond(cancellationToken);
    }

    private static Task<HttpResponseMessage> RefuseAsync(CancellationToken cancellationToken) =>
        throw new HttpRequestException("Provedor simulado fora do ar.");
}
