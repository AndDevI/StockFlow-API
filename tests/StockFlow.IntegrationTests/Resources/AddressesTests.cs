using System.Net;
using StockFlow.IntegrationTests.Support;

namespace StockFlow.IntegrationTests.Resources;

public sealed class AddressesTests(DatabaseFixture fixture) : IntegrationTest(fixture)
{
    private const string ValidAddress =
        """{"cep":"01001-000","logradouro":"Praça da Sé","bairro":"Sé","localidade":"São Paulo","uf":"SP"}""";

    [Fact]
    public async Task GetByZipCode_ValidResponse_ReturnsTheFiveFields()
    {
        Api.AddressProvider.Returns(HttpStatusCode.OK, ValidAddress);

        foreach (var zipCode in new[] { "01001000", "01001-000" })
        {
            Assert.Equal(
                new AddressBody("01001000", "Praça da Sé", "Sé", "São Paulo", "SP"),
                await Client.GetOkAsync<AddressBody>($"/addresses/zip/{zipCode}"));
        }

        Assert.All(
            Api.AddressProvider.RequestedUris,
            uri => Assert.Equal("https://viacep.com.br/ws/01001000/json/", uri?.AbsoluteUri));
        Assert.Equal(2, Api.AddressProvider.RequestedUris.Count);
    }

    [Fact]
    public async Task GetByZipCode_WithoutStreetAndNeighborhood_ReturnsThemAsNull()
    {
        Api.AddressProvider.Returns(
            HttpStatusCode.OK,
            """{"logradouro":"","bairro":"","localidade":"Cidade Fictícia","uf":"MG"}""");

        Assert.Equal(
            new AddressBody("35000000", null, null, "Cidade Fictícia", "MG"),
            await Client.GetOkAsync<AddressBody>("/addresses/zip/35000000"));
    }

    [Fact]
    public async Task GetByZipCode_InvalidZipCode_IsRejectedWithoutCallingTheProvider()
    {
        foreach (var zipCode in new[] { "0100100", "010010000", "abcdefgh", "0100-1000" })
        {
            var problem = (await Client.GetAsync($"/addresses/zip/{zipCode}")).ReadProblem(400, "validation_error");

            Assert.Equal("zipCode", Assert.Single(problem.Errors.Keys));
        }

        Assert.Empty(Api.AddressProvider.RequestedUris);
    }

    [Theory]
    [InlineData("""{"erro":true}""")]
    [InlineData("""{"erro":"true"}""")]
    public async Task GetByZipCode_UnknownZipCode_IsNotFound(string body)
    {
        Api.AddressProvider.Returns(HttpStatusCode.OK, body);

        (await Client.GetAsync("/addresses/zip/99999999")).ReadProblem(404, "zip_code_not_found");
    }

    [Theory]
    [InlineData(HttpStatusCode.BadRequest, ValidAddress)]
    [InlineData(HttpStatusCode.NotFound, ValidAddress)]
    [InlineData(HttpStatusCode.InternalServerError, ValidAddress)]
    [InlineData(HttpStatusCode.OK, "<html>manutenção</html>")]
    [InlineData(HttpStatusCode.OK, "")]
    [InlineData(HttpStatusCode.OK, """{"logradouro":"Praça da Sé","uf":"SP"}""")]
    [InlineData(HttpStatusCode.OK, """{"erro":"\uD800"}""")]
    public async Task GetByZipCode_UnusableResponse_IsProviderFailure(HttpStatusCode statusCode, string body)
    {
        Api.AddressProvider.Returns(statusCode, body);

        (await Client.GetAsync("/addresses/zip/01001000")).ReadProblem(502, "address_provider_error");
        Api.Logs.SingleEvent("AddressProviderFailed");
    }

    [Fact]
    public async Task GetByZipCode_ConnectionFailure_IsProviderFailure()
    {
        (await Client.GetAsync("/addresses/zip/01001000")).ReadProblem(502, "address_provider_error");

        Assert.Single(Api.AddressProvider.RequestedUris);
    }

    [Fact]
    public async Task GetByZipCode_SlowProvider_IsTimeout()
    {
        await using var api = new ApiFactory(ApiFactory.OfflineConnectionString)
        {
            Settings = new Dictionary<string, string> { ["ViaCep:Timeout"] = "00:00:00.100" }
        };

        api.AddressProvider.NeverResponds();

        (await new StockFlowClient(api.CreateClient()).GetAsync("/addresses/zip/01001000"))
            .ReadProblem(504, "address_provider_timeout");
    }
}
