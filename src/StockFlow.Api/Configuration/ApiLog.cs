namespace StockFlow.Api.Configuration;

internal static partial class ApiLog
{
    [LoggerMessage(
        EventId = 3001,
        EventName = "BusinessRuleRejected",
        Level = LogLevel.Information,
        Message = "Regra recusou a operação: {Code} em {HttpMethod} {Route}, trace {TraceId}")]
    internal static partial void BusinessRuleRejected(
        this ILogger logger,
        string code,
        string httpMethod,
        string? route,
        string traceId);

    [LoggerMessage(
        EventId = 3002,
        EventName = "ConcurrencyConflict",
        Level = LogLevel.Warning,
        Message = "Conflito de concorrência: {Code} em {HttpMethod} {Route}, trace {TraceId}")]
    internal static partial void ConcurrencyConflict(
        this ILogger logger,
        string code,
        string httpMethod,
        string? route,
        string traceId);

    [LoggerMessage(
        EventId = 3003,
        EventName = "UnhandledException",
        Level = LogLevel.Error,
        Message = "Falha não tratada em {HttpMethod} {Route}, trace {TraceId}")]
    internal static partial void UnhandledException(
        this ILogger logger,
        Exception exception,
        string httpMethod,
        string? route,
        string traceId);

    [LoggerMessage(
        EventId = 3004,
        EventName = "RequestAborted",
        Level = LogLevel.Debug,
        Message = "Requisição cancelada pelo cliente em {HttpMethod} {Route}")]
    internal static partial void RequestAborted(this ILogger logger, string httpMethod, string? route);
}
