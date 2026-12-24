using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace StockFlow.Api.Configuration;

public static class InvalidRequestResponseFactory
{
    private const string JsonRoot = "$";
    private const string InvalidBody = "O corpo da requisição deve ser um objeto JSON válido.";
    private const string InvalidField = "Campo desconhecido, repetido ou com valor em formato incorreto.";

    public static IActionResult Create(ActionContext context)
    {
        var errors = new ModelStateDictionary();

        foreach (var (key, entry) in context.ModelState)
        {
            var field = FieldNameOf(key);

            foreach (var error in entry.Errors)
            {
                errors.TryAddModelError(field, MessageOf(error, field));
            }
        }

        var problem = context.HttpContext.RequestServices
            .GetRequiredService<ProblemDetailsFactory>()
            .CreateValidationProblemDetails(context.HttpContext, errors, StatusCodes.Status400BadRequest);

        return new BadRequestObjectResult(problem) { ContentTypes = { ProblemResponse.ContentType } };
    }

    private static string FieldNameOf(string key)
    {
        var path = key.StartsWith(JsonRoot, StringComparison.Ordinal) ? key[JsonRoot.Length..].TrimStart('.') : key;

        return path.Length == 0
            ? ProblemResponse.BodyField
            : string.Join('.', path.Split('.').Select(JsonNamingPolicy.CamelCase.ConvertName));
    }

    private static string MessageOf(ModelError error, string field)
    {
        if (!string.IsNullOrEmpty(error.ErrorMessage))
        {
            return error.ErrorMessage;
        }

        return field == ProblemResponse.BodyField ? InvalidBody : InvalidField;
    }
}
