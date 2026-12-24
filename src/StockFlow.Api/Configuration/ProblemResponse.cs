using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using StockFlow.Domain.Exceptions;

namespace StockFlow.Api.Configuration;

public static class ProblemResponse
{
    public const string ContentType = "application/problem+json";
    public const string BodyField = "body";

    private const string ErrorsKey = "errors";

    public static Task WriteAsync(HttpContext httpContext, ProblemDetails problem)
    {
        if (problem is not HttpValidationProblemDetails
            && DomainErrorCodes.ValidationError.Equals(problem.Extensions[ProblemDefaults.CodeKey]))
        {
            problem.Extensions[ErrorsKey] = new Dictionary<string, string?[]> { [BodyField] = [problem.Detail] };
        }

        httpContext.Response.StatusCode = problem.Status ?? StatusCodes.Status500InternalServerError;

        return httpContext.Response.WriteAsJsonAsync(
            problem,
            problem.GetType(),
            options: null,
            contentType: ContentType);
    }

    public static Task WriteStatusCodeAsync(HttpContext httpContext)
    {
        var factory = httpContext.RequestServices.GetRequiredService<ProblemDetailsFactory>();

        return WriteAsync(httpContext, factory.CreateProblemDetails(httpContext, httpContext.Response.StatusCode));
    }
}
