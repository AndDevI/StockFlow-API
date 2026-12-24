using System.Net.Http.Headers;
using System.Text;
using StockFlow.IntegrationTests.Support;

namespace StockFlow.IntegrationTests.Operations;

public sealed class RequestLimitTests
{
    private const int LimitInBytes = 65_536;
    private const int LimitWithoutChunkHeaders = 65_000;
    private const string Prefix = """{"sku":"A","name":"Item","unitPrice":1,"description":""" + "\"";
    private const string Suffix = "\"}";

    [Theory]
    [InlineData(false, LimitInBytes)]
    [InlineData(true, LimitWithoutChunkHeaders)]
    public async Task Post_BodyAboveTheLimitOnKestrel_IsTooLarge(bool isChunked, int acceptedLength)
    {
        await using var api = new ApiFactory(ApiFactory.OfflineConnectionString)
        {
            Settings = new Dictionary<string, string> { ["Kestrel:Endpoints:Http:Url"] = "http://127.0.0.1:0" }
        };

        api.UseKestrel();

        var client = new StockFlowClient(api.CreateClient());
        var problem = (await SendAsync(client, acceptedLength, isChunked)).ReadProblem(400, "validation_error");

        Assert.Equal("description", Assert.Single(problem.Errors.Keys));
        (await SendAsync(client, LimitInBytes + 1, isChunked)).ReadProblem(413, "payload_too_large");
    }

    private static Task<ApiResponse> SendAsync(StockFlowClient client, int length, bool isChunked)
    {
        var description = new string('d', length - Prefix.Length - Suffix.Length);
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/products")
        {
            Content = new ByteArrayContent(Encoding.UTF8.GetBytes(Prefix + description + Suffix))
        };

        request.Content.Headers.ContentType = new MediaTypeHeaderValue("application/json");
        request.Headers.TransferEncodingChunked = isChunked;

        return client.SendAsync(request);
    }
}
