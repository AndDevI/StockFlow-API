using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using StockFlow.Application.Exceptions;
using StockFlow.Domain.Exceptions;
using StockFlow.Infrastructure.Persistence;

namespace StockFlow.Api.Configuration;

public sealed class GlobalExceptionHandler(
    ProblemDetailsFactory problemDetailsFactory,
    ILogger<GlobalExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        if (httpContext.RequestAborted.IsCancellationRequested)
        {
            httpContext.Response.StatusCode = StatusCodes.Status499ClientClosedRequest;
            logger.RequestAborted(httpContext.Request.Method, RouteOf(httpContext));

            return true;
        }

        var failure = DatabaseErrorTranslator.Translate(exception) ?? exception;

        Log(httpContext, failure);
        await ProblemResponse.WriteAsync(httpContext, CreateProblem(httpContext, failure));

        return true;
    }

    private static int StatusCodeOf(Exception failure) =>
        failure switch
        {
            DomainValidationException => StatusCodes.Status400BadRequest,
            NotFoundException => StatusCodes.Status404NotFound,
            BusinessRuleException or ConflictException or ConcurrencyConflictException => StatusCodes.Status409Conflict,
            ExternalServiceException => StatusCodes.Status502BadGateway,
            ExternalServiceTimeoutException => StatusCodes.Status504GatewayTimeout,
            BadHttpRequestException badRequest => badRequest.StatusCode,
            _ => StatusCodes.Status500InternalServerError
        };

    private static string? CodeOf(Exception failure) =>
        failure switch
        {
            DomainException domainFailure => domainFailure.Code,
            AppException applicationFailure => applicationFailure.Code,
            _ => null
        };

    private static string? RouteOf(HttpContext httpContext)
    {
        var endpoint = httpContext.Features.Get<IExceptionHandlerFeature>()?.Endpoint ?? httpContext.GetEndpoint();

        return (endpoint as RouteEndpoint)?.RoutePattern.RawText;
    }

    private ProblemDetails CreateProblem(HttpContext httpContext, Exception failure)
    {
        var statusCode = StatusCodeOf(failure);

        if (CodeOf(failure) is not { } code)
        {
            return problemDetailsFactory.CreateProblemDetails(httpContext, statusCode);
        }

        var problem = failure is DomainValidationException validation
            ? CreateValidationProblem(httpContext, statusCode, validation)
            : problemDetailsFactory.CreateProblemDetails(httpContext, statusCode, detail: failure.Message);

        problem.Extensions[ProblemDefaults.CodeKey] = code;

        return problem;
    }

    private ValidationProblemDetails CreateValidationProblem(
        HttpContext httpContext,
        int statusCode,
        DomainValidationException validation)
    {
        var errors = new ModelStateDictionary();

        errors.AddModelError(validation.Field, validation.Message);

        return problemDetailsFactory.CreateValidationProblemDetails(
            httpContext,
            errors,
            statusCode,
            detail: validation.Message);
    }

    private void Log(HttpContext httpContext, Exception failure)
    {
        var httpMethod = httpContext.Request.Method;
        var route = RouteOf(httpContext);
        var traceId = ProblemDefaults.TraceIdOf(httpContext);

        switch (failure)
        {
            case DomainValidationException or NotFoundException or BadHttpRequestException:
            case ExternalServiceException or ExternalServiceTimeoutException:
                break;
            case BusinessRuleException rejection:
                logger.BusinessRuleRejected(rejection.Code, httpMethod, route, traceId);
                break;
            case ConflictException conflict:
                logger.BusinessRuleRejected(conflict.Code, httpMethod, route, traceId);
                break;
            case ConcurrencyConflictException conflict:
                logger.ConcurrencyConflict(conflict.Code, httpMethod, route, traceId);
                break;
            default:
                logger.UnhandledException(failure, httpMethod, route, traceId);
                break;
        }
    }
}
