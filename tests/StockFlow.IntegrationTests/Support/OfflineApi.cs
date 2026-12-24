namespace StockFlow.IntegrationTests.Support;

public sealed class OfflineApi : IDisposable
{
    internal ApiFactory Api { get; } = new(ApiFactory.OfflineConnectionString);

    public void Dispose() => Api.Dispose();
}
