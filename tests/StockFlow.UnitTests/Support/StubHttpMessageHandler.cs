namespace StockFlow.UnitTests.Support;

internal sealed class StubHttpMessageHandler(
    Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> respond) : HttpMessageHandler
{
    public List<Uri?> RequestedUris { get; } = [];

    public static StubHttpMessageHandler Returning(Func<HttpResponseMessage> createResponse) =>
        new((_, _) => Task.FromResult(createResponse()));

    public static StubHttpMessageHandler NeverResponding() =>
        new(async (_, cancellationToken) =>
        {
            await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);

            throw new InvalidOperationException("A espera infinita terminou sem cancelamento.");
        });

    protected override Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        RequestedUris.Add(request.RequestUri);

        return respond(request, cancellationToken);
    }
}
