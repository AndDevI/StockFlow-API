using Microsoft.Extensions.Logging;

namespace StockFlow.Infrastructure.Logging;

internal static partial class InfrastructureLog
{
    [LoggerMessage(
        EventId = 2001,
        EventName = "AddressProviderFailed",
        Level = LogLevel.Warning,
        Message = "Falha no provedor de endereço: {Reason}, status {UpstreamStatusCode}, {ElapsedMs} ms")]
    internal static partial void AddressProviderFailed(
        this ILogger logger,
        string reason,
        int? upstreamStatusCode,
        long elapsedMs);

    [LoggerMessage(
        EventId = 2002,
        EventName = "AddressProviderTimeout",
        Level = LogLevel.Warning,
        Message = "Timeout do provedor de endereço: {ElapsedMs} ms de {TimeoutMs} ms")]
    internal static partial void AddressProviderTimeout(this ILogger logger, long elapsedMs, long timeoutMs);
}
