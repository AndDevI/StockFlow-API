using System.Net;
using System.Net.Http.Headers;
using System.Text;
using Microsoft.Extensions.Logging;
using StockFlow.Application.DTOs;
using StockFlow.Application.Exceptions;
using StockFlow.Domain.Exceptions;
using StockFlow.Infrastructure.Integrations;
using StockFlow.UnitTests.Support;

namespace StockFlow.UnitTests.Infrastructure;

public sealed class ViaCepAddressLookupTests
{
    private const string ZipCode = "01001000";
    private const string ValidBody =
        """
        {
          "cep": "01001-000",
          "logradouro": "Praça da Sé",
          "complemento": "lado ímpar",
          "bairro": "Sé",
          "localidade": "São Paulo",
          "uf": "SP",
          "estado": "São Paulo",
          "ibge": "3550308"
        }
        """;

    private readonly RecordingLogger<ViaCepAddressLookup> _logger = new();

    [Theory]
    [InlineData("01001000")]
    [InlineData("01001-000")]
    public async Task FindByZipCodeAsync_ValidResponse_MapsTheFiveFields(string zipCode)
    {
        var handler = Json(ValidBody);

        var address = await CreateLookup(handler).FindByZipCodeAsync(zipCode, CancellationToken.None);

        Assert.Equal(new AddressDto(ZipCode, "Praça da Sé", "Sé", "São Paulo", "SP"), address);
        Assert.Equal([new Uri("https://viacep.com.br/ws/01001000/json/")], handler.RequestedUris);
        Assert.Empty(_logger.Entries);
    }

    [Theory]
    [InlineData("""{ "logradouro": "", "bairro": "  ", "localidade": "Cidade Fictícia", "uf": "SP" }""")]
    [InlineData("""{ "logradouro": null, "localidade": "Cidade Fictícia", "uf": "SP", "erro": false }""")]
    [InlineData("""{ "localidade": "Cidade Fictícia", "uf": "SP", "erro": "false" }""")]
    public async Task FindByZipCodeAsync_WithoutStreetAndNeighborhood_ReturnsNullFields(string body)
    {
        var address = await CreateLookup(Json(body)).FindByZipCodeAsync(ZipCode, CancellationToken.None);

        Assert.Equal(new AddressDto(ZipCode, null, null, "Cidade Fictícia", "SP"), address);
    }

    [Theory]
    [InlineData("""{ "erro": true }""")]
    [InlineData("""{ "erro": "true" }""")]
    [InlineData("""{ "erro": "True" }""")]
    public async Task FindByZipCodeAsync_UnknownZipCode_ReturnsNullWithoutWarning(string body)
    {
        Assert.Null(await CreateLookup(Json(body)).FindByZipCodeAsync(ZipCode, CancellationToken.None));
        Assert.Empty(_logger.Entries);
    }

    [Theory]
    [InlineData("0100100")]
    [InlineData("010010000")]
    [InlineData("0100-1000")]
    [InlineData("01001-00a")]
    [InlineData("abcdefgh")]
    [InlineData("٠١٠٠١٠٠٠")]
    [InlineData("01001000\n")]
    [InlineData("../01001")]
    [InlineData("..%2F..")]
    [InlineData("01001000@host")]
    [InlineData("")]
    public async Task FindByZipCodeAsync_InvalidZipCode_NeverCallsTheProvider(string zipCode)
    {
        var handler = Json(ValidBody);

        var exception = await Assert.ThrowsAsync<DomainValidationException>(
            () => CreateLookup(handler).FindByZipCodeAsync(zipCode, CancellationToken.None));

        Assert.Equal("zipCode", exception.Field);
        Assert.Empty(handler.RequestedUris);
    }

    [Theory]
    [InlineData(HttpStatusCode.Found)]
    [InlineData(HttpStatusCode.BadRequest)]
    [InlineData(HttpStatusCode.NotFound)]
    [InlineData(HttpStatusCode.TooManyRequests)]
    [InlineData(HttpStatusCode.InternalServerError)]
    public async Task FindByZipCodeAsync_UnsuccessfulStatus_IsProviderFailure(HttpStatusCode statusCode)
    {
        var handler = StubHttpMessageHandler.Returning(() => new HttpResponseMessage(statusCode)
        {
            Content = new StringContent(ValidBody),
            Headers = { Location = new Uri("http://127.0.0.1/interno") }
        });

        await AssertProviderFailureAsync(handler, "status_code", (int)statusCode);
        Assert.Single(handler.RequestedUris);
    }

    [Theory]
    [InlineData("")]
    [InlineData("null")]
    [InlineData("[]")]
    [InlineData("\"texto\"")]
    [InlineData("{ \"localidade\": ")]
    [InlineData("<html><body>Manutenção</body></html>")]
    [InlineData("""{ "localidade": 10, "uf": "SP" }""")]
    [InlineData("""{ "uf": "SP" }""")]
    [InlineData("""{ "localidade": "Cidade Fictícia" }""")]
    [InlineData("""{ "localidade": "  ", "uf": "SP" }""")]
    [InlineData("""{ "localidade": "\uD800", "uf": "SP" }""")]
    [InlineData("""{ "erro": "\uD800" }""")]
    public async Task FindByZipCodeAsync_UnusableBody_IsProviderFailure(string body) =>
        await AssertProviderFailureAsync(Json(body), "invalid_json", 200);

    [Fact]
    public async Task FindByZipCodeAsync_InvalidUtf8_IsProviderFailure()
    {
        byte[] body = [.. "{\"localidade\":\""u8, 0xFF, 0xFE, .. "\",\"uf\":\"SP\"}"u8];

        await AssertProviderFailureAsync(Bytes(body, "application/json"), "invalid_json", 200);
    }

    [Fact]
    public async Task FindByZipCodeAsync_UnknownCharset_DoesNotAffectTheReading()
    {
        const string ContentType = "application/json; charset=inexistente";

        var address = await CreateLookup(Bytes(Encoding.UTF8.GetBytes(ValidBody), ContentType))
            .FindByZipCodeAsync(ZipCode, CancellationToken.None);

        Assert.Equal("São Paulo", address?.City);
        await AssertProviderFailureAsync(Bytes("<html></html>"u8.ToArray(), ContentType), "invalid_json", 200);
    }

    [Fact]
    public async Task FindByZipCodeAsync_OversizedBody_IsProviderFailure()
    {
        var body = $$"""{ "localidade": "{{new string('a', 100_000)}}", "uf": "SP" }""";

        await AssertProviderFailureAsync(Json(body), "network_error", null);
    }

    [Fact]
    public async Task FindByZipCodeAsync_ConnectionFailure_IsProviderFailure()
    {
        var failure = new HttpRequestException("Host inexistente.");

        var exception = await AssertProviderFailureAsync(
            new StubHttpMessageHandler((_, _) => Task.FromException<HttpResponseMessage>(failure)),
            "network_error",
            null);

        Assert.Same(failure, exception.InnerException);
    }

    [Fact]
    public async Task FindByZipCodeAsync_SlowProvider_IsTimeout()
    {
        var lookup = CreateLookup(StubHttpMessageHandler.NeverResponding(), TimeSpan.FromMilliseconds(50));

        var exception = await Assert.ThrowsAsync<ExternalServiceTimeoutException>(
            () => lookup.FindByZipCodeAsync(ZipCode, CancellationToken.None));

        Assert.Equal("address_provider_timeout", exception.Code);
        AssertWarning(2002, "AddressProviderTimeout", ("TimeoutMs", 50L));
    }

    [Fact]
    public async Task FindByZipCodeAsync_CallerCancellation_IsPropagatedWithoutWarning()
    {
        using var cancellation = new CancellationTokenSource();
        var lookup = CreateLookup(StubHttpMessageHandler.NeverResponding());

        var pending = lookup.FindByZipCodeAsync(ZipCode, cancellation.Token);
        await cancellation.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => pending);
        Assert.Empty(_logger.Entries);
    }

    private static StubHttpMessageHandler Json(string body) =>
        Bytes(Encoding.UTF8.GetBytes(body), "application/json; charset=utf-8");

    private static StubHttpMessageHandler Bytes(byte[] body, string contentType) =>
        StubHttpMessageHandler.Returning(() =>
        {
            var content = new ByteArrayContent(body);
            content.Headers.ContentType = MediaTypeHeaderValue.Parse(contentType);

            return new HttpResponseMessage(HttpStatusCode.OK) { Content = content };
        });

    private ViaCepAddressLookup CreateLookup(HttpMessageHandler handler, TimeSpan? timeout = null) =>
        new(
            new HttpClient(handler)
            {
                BaseAddress = ViaCepOptions.BaseAddress,
                Timeout = timeout ?? TimeSpan.FromSeconds(5),
                MaxResponseContentBufferSize = 65_536
            },
            _logger);

    private async Task<ExternalServiceException> AssertProviderFailureAsync(
        HttpMessageHandler handler,
        string reason,
        int? statusCode)
    {
        _logger.Entries.Clear();

        var exception = await Assert.ThrowsAsync<ExternalServiceException>(
            () => CreateLookup(handler).FindByZipCodeAsync(ZipCode, CancellationToken.None));

        Assert.Equal("address_provider_error", exception.Code);
        AssertWarning(2001, "AddressProviderFailed", ("Reason", reason), ("UpstreamStatusCode", statusCode));

        return exception;
    }

    private void AssertWarning(int eventId, string eventName, params (string Key, object? Value)[] fields)
    {
        var entry = Assert.Single(_logger.Entries);

        Assert.Equal(LogLevel.Warning, entry.Level);
        Assert.Equal(eventId, entry.EventId.Id);
        Assert.Equal(eventName, entry.EventId.Name);
        Assert.All(fields, field => Assert.Equal(field.Value, entry.Fields[field.Key]));
        Assert.DoesNotContain(ZipCode, entry.Message, StringComparison.Ordinal);
        Assert.All(entry.Fields.Values, value => Assert.NotEqual(ZipCode, value?.ToString()));
    }
}
