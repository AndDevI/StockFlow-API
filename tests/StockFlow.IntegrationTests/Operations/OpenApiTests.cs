using System.Net;
using System.Text.Json;
using StockFlow.IntegrationTests.Support;

namespace StockFlow.IntegrationTests.Operations;

public sealed class OpenApiTests : IClassFixture<OfflineApi>
{
    private const string DocumentPath = "/openapi/v1.json";

    private static readonly SortedDictionary<string, string> ExpectedResponses = new(StringComparer.Ordinal)
    {
        ["POST /api/v1/products"] = "201 400 409 413 415 500",
        ["GET /api/v1/products"] = "200 400 500",
        ["GET /api/v1/products/{id}"] = "200 400 404 500",
        ["PUT /api/v1/products/{id}"] = "200 400 404 409 413 415 500",
        ["PATCH /api/v1/products/{id}/status"] = "200 400 404 409 413 415 500",
        ["POST /api/v1/customers"] = "201 400 409 413 415 500",
        ["GET /api/v1/customers"] = "200 400 500",
        ["GET /api/v1/customers/{id}"] = "200 400 404 500",
        ["PUT /api/v1/customers/{id}"] = "200 400 404 409 413 415 500",
        ["PATCH /api/v1/customers/{id}/status"] = "200 400 404 409 413 415 500",
        ["GET /api/v1/customers/{id}/orders"] = "200 400 404 500",
        ["POST /api/v1/orders"] = "201 400 404 409 413 415 500",
        ["GET /api/v1/orders"] = "200 400 500",
        ["GET /api/v1/orders/{id}"] = "200 400 404 500",
        ["POST /api/v1/orders/{id}/confirm"] = "200 400 404 409 500",
        ["POST /api/v1/orders/{id}/cancel"] = "200 400 404 409 500",
        ["POST /api/v1/stock/movements"] = "201 400 404 409 413 415 500",
        ["GET /api/v1/stock/movements"] = "200 400 500",
        ["GET /api/v1/stock/movements/{id}"] = "200 400 404 500",
        ["GET /api/v1/addresses/zip/{cep}"] = "200 400 404 500 502 504"
    };

    private readonly HttpClient _http;

    public OpenApiTests(OfflineApi offline)
    {
        _http = offline.Api.CreateClient();
    }

    [Fact]
    public async Task Development_EveryOperation_ListsItsResponses()
    {
        var operations = await ReadOperationsAsync();
        var responses = operations.ToDictionary(
            operation => operation.Key,
            operation => string.Join(' ', ResponsesOf(operation.Value).Select(response => response.Name).Order()));

        Assert.Equal(ExpectedResponses, new SortedDictionary<string, string>(responses, StringComparer.Ordinal));
        Assert.All(
            operations.Values.SelectMany(ResponsesOf).Where(response => response.Name[0] is '4' or '5'),
            response => Assert.True(
                response.Value.GetProperty("content").TryGetProperty("application/problem+json", out _)));
    }

    [Theory]
    [InlineData("GET /api/v1/products", "isActive name page pageSize sku")]
    [InlineData("GET /api/v1/customers", "isActive name page pageSize")]
    [InlineData("GET /api/v1/customers/{id}/orders", "page pageSize")]
    [InlineData("GET /api/v1/orders", "customerId from page pageSize status to")]
    [InlineData("GET /api/v1/stock/movements", "from page pageSize productId to type")]
    public async Task Development_EveryList_DescribesItsParameters(string operation, string expected)
    {
        var parameters = (await ReadOperationsAsync())[operation]
            .GetProperty("parameters")
            .EnumerateArray()
            .Where(parameter => parameter.GetProperty("in").GetString() == "query")
            .Select(parameter => parameter.GetProperty("name").GetString())
            .Order(StringComparer.Ordinal);

        Assert.Equal(expected, string.Join(' ', parameters));
    }

    [Fact]
    public async Task Development_Enums_AreDescribedAsText()
    {
        var schemas = await ReadSchemasAsync();

        Assert.Equal(["pending", "confirmed", "canceled"], TextEnumOf(schemas.GetProperty("OrderStatus")));
        Assert.Equal(
            ["manualIn", "manualOut", "orderOut", "orderReversal"],
            TextEnumOf(schemas.GetProperty("StockMovementType")));
    }

    [Fact]
    public async Task Development_ManualMovement_AcceptsOnlyManualTypes()
    {
        var request = (await ReadSchemasAsync()).GetProperty("CreateStockMovementRequest");

        Assert.Equal(["manualIn", "manualOut"], TextEnumOf(request.GetProperty("properties").GetProperty("type")));
    }

    [Fact]
    public async Task Development_Money_IsNotDescribedAsFloatingPoint() =>
        Assert.DoesNotContain("\"double\"", await _http.GetStringAsync(DocumentPath), StringComparison.Ordinal);

    [Fact]
    public async Task Development_Interface_IsAvailable() =>
        Assert.Contains("swagger-ui", await _http.GetStringAsync("/swagger"), StringComparison.Ordinal);

    [Fact]
    public async Task Production_DocumentAndInterface_DoNotExist()
    {
        await using var api = new ApiFactory(ApiFactory.OfflineConnectionString) { EnvironmentName = "Production" };
        var client = new StockFlowClient(api.CreateClient());

        foreach (var path in new[] { "/swagger", "/swagger/index.html", DocumentPath })
        {
            (await client.GetRootAsync(path)).ReadProblem(404, "route_not_found");
        }

        (await client.GetRootAsync("/health")).AssertPlainText(HttpStatusCode.OK, "Healthy");
    }

    private static IEnumerable<JsonProperty> ResponsesOf(JsonElement operation) =>
        operation.GetProperty("responses").EnumerateObject();

    private static IEnumerable<string?> TextEnumOf(JsonElement schema)
    {
        Assert.Equal("string", schema.GetProperty("type").GetString());

        return schema.GetProperty("enum").EnumerateArray().Select(value => value.GetString());
    }

    private async Task<Dictionary<string, JsonElement>> ReadOperationsAsync() =>
        (await ReadDocumentAsync())
            .GetProperty("paths")
            .EnumerateObject()
            .SelectMany(path => path.Value.EnumerateObject().Select(operation => (path.Name, operation)))
            .ToDictionary(
                item => $"{item.operation.Name.ToUpperInvariant()} {item.Name}",
                item => item.operation.Value);

    private async Task<JsonElement> ReadSchemasAsync() =>
        (await ReadDocumentAsync()).GetProperty("components").GetProperty("schemas");

    private async Task<JsonElement> ReadDocumentAsync() =>
        JsonDocument.Parse(await _http.GetStringAsync(DocumentPath)).RootElement;
}
