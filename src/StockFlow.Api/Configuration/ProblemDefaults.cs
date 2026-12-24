using System.Diagnostics;
using StockFlow.Domain.Exceptions;

namespace StockFlow.Api.Configuration;

public static class ProblemDefaults
{
    public const string CodeKey = "code";
    public const string TraceIdKey = "traceId";

    private static readonly Dictionary<int, string> Titles = new()
    {
        [StatusCodes.Status400BadRequest] = "Requisição inválida",
        [StatusCodes.Status404NotFound] = "Não encontrado",
        [StatusCodes.Status405MethodNotAllowed] = "Método não permitido",
        [StatusCodes.Status409Conflict] = "Conflito com o estado atual",
        [StatusCodes.Status413PayloadTooLarge] = "Corpo da requisição grande demais",
        [StatusCodes.Status415UnsupportedMediaType] = "Formato não suportado",
        [StatusCodes.Status500InternalServerError] = "Erro interno",
        [StatusCodes.Status502BadGateway] = "Falha no provedor externo",
        [StatusCodes.Status504GatewayTimeout] = "Tempo esgotado no provedor externo"
    };

    private static readonly Dictionary<int, DefaultError> Errors = new()
    {
        [StatusCodes.Status400BadRequest] = new(
            DomainErrorCodes.ValidationError,
            "Um ou mais dados da requisição são inválidos."),
        [StatusCodes.Status404NotFound] = new(
            "route_not_found",
            "A rota solicitada não existe."),
        [StatusCodes.Status405MethodNotAllowed] = new(
            "method_not_allowed",
            "O recurso não aceita este método HTTP."),
        [StatusCodes.Status413PayloadTooLarge] = new(
            "payload_too_large",
            "O corpo da requisição excede o limite de 64 KB."),
        [StatusCodes.Status415UnsupportedMediaType] = new(
            "unsupported_media_type",
            "Envie o corpo em JSON, com Content-Type application/json."),
        [StatusCodes.Status500InternalServerError] = new(
            "internal_error",
            "Ocorreu uma falha inesperada. Use o traceId para localizar o registro no log.")
    };

    public static string TitleFor(int statusCode) =>
        Titles.GetValueOrDefault(statusCode) ?? Titles[FamilyOf(statusCode)];

    public static string CodeFor(int statusCode) => ErrorFor(statusCode).Code;

    public static string DetailFor(int statusCode) => ErrorFor(statusCode).Detail;

    public static string TraceIdOf(HttpContext httpContext) =>
        Activity.Current?.TraceId.ToString() ?? httpContext.TraceIdentifier;

    public static void Customize(ProblemDetailsContext context)
    {
        var problem = context.ProblemDetails;
        var statusCode = problem.Status ?? context.HttpContext.Response.StatusCode;

        problem.Title = TitleFor(statusCode);
        problem.Detail ??= DetailFor(statusCode);
        problem.Extensions[TraceIdKey] = TraceIdOf(context.HttpContext);
        problem.Extensions.TryAdd(CodeKey, CodeFor(statusCode));
    }

    private static DefaultError ErrorFor(int statusCode) =>
        Errors.GetValueOrDefault(statusCode) ?? Errors[FamilyOf(statusCode)];

    private static int FamilyOf(int statusCode) =>
        statusCode >= StatusCodes.Status500InternalServerError
            ? StatusCodes.Status500InternalServerError
            : StatusCodes.Status400BadRequest;

    private sealed record DefaultError(string Code, string Detail);
}
