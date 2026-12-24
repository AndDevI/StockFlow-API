using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;
using StockFlow.Api.Contracts;

namespace StockFlow.Api.Configuration;

public static class OpenApiConfiguration
{
    public const string DocumentPath = "/openapi/v1.json";
    public const string Title = "StockFlow API";

    private static readonly string[] OptionalProblemFields = ["type", "instance"];

    private const string Description =
        """
        API para uso local, sem autenticação.

        - Todo erro usa `application/problem+json`, com `code` estável e `traceId` igual ao do log.
        - Propriedade desconhecida ou repetida no corpo e número enviado como texto respondem 400.
        - Datas seguem ISO 8601. Sem fuso, valem como UTC. Na query, envie o `+` do fuso como `%2B`.
        - Os filtros `from` e `to` formam o intervalo [from, to).
        """;

    public static void Apply(OpenApiOptions options)
    {
        options.AddDocumentTransformer((document, _, _) =>
        {
            document.Info.Title = Title;
            document.Info.Description = Description;

            return Task.CompletedTask;
        });

        options.AddSchemaTransformer((schema, context, _) =>
        {
            var type = context.JsonTypeInfo.Type;

            if (type.IsEnum)
            {
                schema.Type = JsonSchemaType.String;
            }

            if (type == typeof(decimal) || type == typeof(decimal?))
            {
                schema.Format = "decimal";
            }

            if (type == typeof(CreateStockMovementRequest))
            {
                DescribeManualTypes(schema);
            }

            if (type.IsAssignableTo(typeof(ProblemDetails)))
            {
                DescribeProblem(schema);
            }

            return Task.CompletedTask;
        });
    }

    private static void DescribeManualTypes(OpenApiSchema schema)
    {
        schema.Properties ??= new Dictionary<string, IOpenApiSchema>();
        schema.Properties["type"] = new OpenApiSchema
        {
            Type = JsonSchemaType.String,
            Enum = ["manualIn", "manualOut"],
            Description = "Somente movimentos manuais. Os demais tipos são gerados pelos pedidos."
        };
    }

    private static void DescribeProblem(OpenApiSchema schema)
    {
        schema.AdditionalPropertiesAllowed = true;
        schema.Properties ??= new Dictionary<string, IOpenApiSchema>();
        schema.Properties[ProblemDefaults.CodeKey] = new OpenApiSchema
        {
            Type = JsonSchemaType.String,
            Description = "Código estável do erro, como insufficient_stock."
        };
        schema.Properties[ProblemDefaults.TraceIdKey] = new OpenApiSchema
        {
            Type = JsonSchemaType.String,
            Description = "Identificador para localizar a requisição no log."
        };
        schema.Required = schema.Properties.Keys.Except(OptionalProblemFields).ToHashSet();
    }
}
