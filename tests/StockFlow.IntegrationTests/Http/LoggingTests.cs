using System.Net;
using Microsoft.Data.SqlClient;
using StockFlow.IntegrationTests.Support;

namespace StockFlow.IntegrationTests.Http;

public sealed class LoggingTests(DatabaseFixture fixture) : IntegrationTest(fixture)
{
    private const string ZipCode = "87654321";
    private const string Email = "marcador-email@example.com";

    [Fact]
    public async Task EveryFlow_PersonalDataAndSecrets_NeverReachTheLog()
    {
        var body = new
        {
            name = "marcador-nome",
            email = Email,
            zipCode = ZipCode,
            street = "marcador-rua",
            number = "marcador-numero",
            city = "marcador-cidade",
            state = "SP"
        };
        var customer = (await Client.PostAsync("/customers", body)).ReadCreated<CustomerBody>();
        var product = await Client.CreateProductAsync(name: "marcador-produto", description: "marcador-descricao");
        var order = await Client.CreateOrderAsync(customer.Id, (product.Id, 1));

        (await Client.PutAsync($"/customers/{customer.Id}", body)).ReadOk<CustomerBody>();
        (await Client.PostAsync("/customers", body)).ReadProblem(409, "duplicate_email");
        (await Client.PostAsync("/customers", new { name = "marcador-nome", email = "marcador-invalido" }))
            .ReadProblem(400, "validation_error");
        (await Client.GetAsync("/customers?name=marcador-filtro")).ReadOk<ListBody<CustomerBody>>();
        (await Client.GetAsync("/products?name=marcador-filtro&sku=marcador-filtro")).ReadOk<ListBody<ProductBody>>();
        (await Client.MoveStockAsync(product.Id, "manualIn", 1, "marcador-motivo")).ReadCreated<MovementBody>();
        await Database.FailMovementsAsync("OrderOut", product.Id);
        (await Client.ConfirmAsync(order.Id)).ReadProblem(500, "internal_error");
        Api.AddressProvider.Returns(HttpStatusCode.OK, "marcador-provedor");
        (await Client.GetAsync($"/addresses/zip/{ZipCode}")).ReadProblem(502, "address_provider_error");

        var log = Api.Logs.TextWithoutRequestPath;

        Assert.All(
            [
                "CustomerCreated", "CustomerUpdated", "ProductCreated", "OrderCreated", "StockMovementRegistered",
                "BusinessRuleRejected", "UnhandledException", "AddressProviderFailed"
            ],
            eventName => Assert.Contains(eventName, log, StringComparison.Ordinal));
        Assert.DoesNotContain("marcador", log, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(ZipCode, log, StringComparison.Ordinal);
        Assert.DoesNotContain(Password(), log, StringComparison.Ordinal);
    }

    [Fact]
    public async Task OrderFlow_EachOperation_LogsOneEventWithItsIds()
    {
        var customer = await Client.CreateCustomerAsync();
        var product = await Client.CreateProductAsync(stock: 10);
        var order = await Client.CreateConfirmedOrderAsync(customer.Id, (product.Id, 2));

        (await Client.ConfirmAsync(order.Id)).ReadProblem(409, "invalid_order_state");
        (await Client.CancelAsync(order.Id)).ReadOk<OrderBody>();

        Assert.Equal(order.Id, Api.Logs.SingleEvent("OrderCreated").FieldValue("OrderId"));
        Assert.Equal(order.Id, Api.Logs.SingleEvent("OrderConfirmed").FieldValue("OrderId"));
        Assert.Equal(order.Id, Api.Logs.SingleEvent("OrderCanceled").FieldValue("OrderId"));
        Assert.Equal(product.Id, Api.Logs.SingleEvent("StockMovementRegistered").FieldValue("ProductId"));
        Assert.Equal("invalid_order_state", Api.Logs.SingleEvent("BusinessRuleRejected").FieldValue("Code"));
    }

    private static string Password() => new SqlConnectionStringBuilder(TestDatabase.ReadConnectionString()).Password;
}
