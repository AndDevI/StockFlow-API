using System.Net;
using System.Text;
using StockFlow.IntegrationTests.Support;

namespace StockFlow.IntegrationTests.Http;

public sealed class ErrorContractTests(DatabaseFixture fixture) : IntegrationTest(fixture)
{
    public static TheoryData<string> EveryPost => new("/products", "/customers", "/orders", "/stock/movements");

    [Theory]
    [MemberData(nameof(EveryPost))]
    public async Task Post_UnreadableBody_IsRejectedWithoutEffect(string path)
    {
        foreach (var body in new[] { "", "null", "{", "[]", "texto" })
        {
            await AssertInvalidAsync("body", () => Client.PostAsync(path, body));
        }
    }

    [Theory]
    [MemberData(nameof(EveryPost))]
    public async Task Post_AnotherMediaType_IsUnsupported(string path)
    {
        foreach (var mediaType in new[] { "text/plain", "text/json", "application/x-www-form-urlencoded" })
        {
            await AssertRejectedAsync(
                415,
                "unsupported_media_type",
                () => Client.PostAsync(path, new StringContent("{}", Encoding.UTF8, mediaType)));
        }
    }

    [Fact]
    public async Task Post_RepeatedProperty_IsRejectedWithoutEffect() =>
        await AssertInvalidAsync(
            "sku",
            () => Client.PostAsync("/products", """{"sku":"A","sku":"B","name":"Item","unitPrice":1}"""));

    [Theory]
    [InlineData("abc")]
    [InlineData("1.5")]
    [InlineData("0x1")]
    [InlineData("9223372036854775808")]
    public async Task AnyRoute_IdOutsideTheFormat_IsRejected(string id)
    {
        string[] paths =
        [
            "/products/{id}", "/customers/{id}", "/customers/{id}/orders", "/orders/{id}", "/stock/movements/{id}"
        ];

        foreach (var path in paths)
        {
            await AssertInvalidAsync("id", () => Client.GetAsync(path.Replace("{id}", id, StringComparison.Ordinal)));
        }

        await AssertInvalidAsync("id", () => Client.ConfirmAsync(id));
        await AssertInvalidAsync("id", () => Client.CancelAsync(id));
    }

    [Fact]
    public async Task AnyRoute_Unknown_IsNotFound()
    {
        (await Client.GetAsync("/abc")).ReadProblem(404, "route_not_found");
        (await Client.GetRootAsync("/")).ReadProblem(404, "route_not_found");
        (await Client.PostAsync("/orders/1/reverse")).ReadProblem(404, "route_not_found");
    }

    [Theory]
    [InlineData("DELETE", "/products/{product}")]
    [InlineData("DELETE", "/customers/{customer}")]
    [InlineData("DELETE", "/orders/{order}")]
    [InlineData("PUT", "/orders/{order}")]
    [InlineData("PATCH", "/orders/{order}")]
    [InlineData("DELETE", "/stock/movements/{movement}")]
    [InlineData("PUT", "/stock/movements/{movement}")]
    [InlineData("PATCH", "/stock/movements/{movement}")]
    [InlineData("GET", "/orders/{order}/confirm")]
    public async Task ExistingRecord_MethodOutsideTheContract_IsRefusedWithoutEffect(string method, string template)
    {
        var customer = await Client.CreateCustomerAsync();
        var product = await Client.CreateProductAsync();
        var movement = await Client.AddStockAsync(product.Id, 1);
        var order = await Client.CreateOrderAsync(customer.Id, (product.Id, 1));
        var path = template
            .Replace("{product}", $"{product.Id}", StringComparison.Ordinal)
            .Replace("{customer}", $"{customer.Id}", StringComparison.Ordinal)
            .Replace("{movement}", $"{movement.Id}", StringComparison.Ordinal)
            .Replace("{order}", $"{order.Id}", StringComparison.Ordinal);

        await AssertRejectedAsync(405, "method_not_allowed", () => Client.SendAsync(new HttpMethod(method), path));
    }

    [Fact]
    public async Task Put_InvalidBodyForAMissingRecord_ReportsTheBodyFirst()
    {
        await AssertInvalidAsync(
            "unitPrice",
            () => Client.PutAsync($"/products/{long.MaxValue}", new { sku = "A", name = "Item", unitPrice = 0m }));
        await AssertInvalidAsync(
            "email",
            () => Client.PutAsync($"/customers/{long.MaxValue}", new { name = "Ana", email = "abc" }));
    }

    [Fact]
    public async Task AnyError_WithTraceParent_KeepsTheTraceIdOfTheCaller()
    {
        const string traceId = "4bf92f3577b34da6a3ce929d0e0e4736";
        var request = new HttpRequestMessage(HttpMethod.Get, "/api/v1/products/0");

        request.Headers.Add("traceparent", $"00-{traceId}-00f067aa0ba902b7-01");

        Assert.Equal(traceId, (await Client.SendAsync(request)).ReadProblem(404, "product_not_found").TraceId);
    }

    [Fact]
    public async Task AnyRequest_FromAnotherOrigin_ReceivesNoPermission()
    {
        using var http = Api.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/v1/products");

        request.Headers.Add("Origin", "https://exemplo.test");

        using var response = await http.SendAsync(request);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.DoesNotContain(
            response.Headers,
            header => header.Key.StartsWith("Access-Control-", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task AnyRequest_ToAnotherHost_IsRefused()
    {
        var request = new HttpRequestMessage(HttpMethod.Get, "/api/v1/products") { Headers = { Host = "exemplo.test" } };

        Assert.Equal(HttpStatusCode.BadRequest, (await Client.SendAsync(request)).StatusCode);
    }
}
