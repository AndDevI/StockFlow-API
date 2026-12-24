using System.Net;
using System.Text.Json;

namespace StockFlow.IntegrationTests.Support;

internal sealed record ApiResponse(HttpStatusCode StatusCode, string? MediaType, Uri? Location, string Text)
{
    private const string ProblemMediaType = "application/problem+json";

    private static readonly string[] ForbiddenInErrors =
    [
        "StockFlow.", "System.", "Microsoft.", "Exception", "exception", "   at ", "SELECT ", "INSERT ", "UPDATE ", "DELETE ",
        "constraint", "CK_", "UX_", "FK_", "_Tests", "The field", "The JSON value", "The request", "The value",
        "is required", "is not valid", "was not found", "An error occurred"
    ];

    private static readonly HashSet<string> CodesWithErrors = ["validation_error", "order_total_overflow"];

    public static async Task<ApiResponse> ReadAsync(HttpResponseMessage response) =>
        new(
            response.StatusCode,
            response.Content.Headers.ContentType?.MediaType,
            response.Headers.Location,
            await response.Content.ReadAsStringAsync());

    public T ReadOk<T>()
        where T : notnull => Read<T>(HttpStatusCode.OK);

    public T ReadCreated<T>()
        where T : notnull => Read<T>(HttpStatusCode.Created);

    public void AssertPlainText(HttpStatusCode expected, string text)
    {
        Assert.Equal((expected, "text/plain", text), (StatusCode, MediaType, Text));
    }

    public Problem ReadProblem(int status, string code)
    {
        Assert.True(status == (int)StatusCode, $"Esperado {status} {code}, recebido {(int)StatusCode}: {Text}");
        Assert.Equal(ProblemMediaType, MediaType);
        Assert.All(
            ForbiddenInErrors,
            fragment => Assert.DoesNotContain(fragment, Text, StringComparison.Ordinal));

        var body = JsonDocument.Parse(Text).RootElement;

        Assert.Equal(code, RequiredText(body, "code"));
        Assert.Equal(status, body.GetProperty("status").GetInt32());
        Assert.NotEmpty(RequiredText(body, "title"));

        var traceId = RequiredText(body, "traceId");

        Assert.Matches("^[0-9a-f]{32}$", traceId);

        return new Problem(RequiredText(body, "detail"), traceId, ReadErrors(body, code));
    }

    private static string RequiredText(JsonElement body, string property)
    {
        var text = body.GetProperty(property).GetString();

        Assert.False(string.IsNullOrWhiteSpace(text), $"O campo {property} está vazio.");

        return text;
    }

    private static Dictionary<string, string[]> ReadErrors(JsonElement body, string code)
    {
        var hasErrors = body.TryGetProperty("errors", out var errors);

        Assert.Equal(CodesWithErrors.Contains(code), hasErrors);

        if (!hasErrors)
        {
            return [];
        }

        var messages = errors.Deserialize<Dictionary<string, string[]>>()!;

        Assert.NotEmpty(messages);
        Assert.All(messages.Values, texts => Assert.All(texts, text => Assert.False(string.IsNullOrWhiteSpace(text))));
        Assert.All(messages.Values, Assert.NotEmpty);

        return messages;
    }

    private T Read<T>(HttpStatusCode expected)
        where T : notnull
    {
        Assert.True(expected == StatusCode, $"Esperado {(int)expected}, recebido {(int)StatusCode}: {Text}");
        Assert.Equal("application/json", MediaType);

        return StrictJson.Read<T>(Text);
    }
}
