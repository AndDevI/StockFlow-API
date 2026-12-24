using StockFlow.IntegrationTests.Support;

namespace StockFlow.IntegrationTests.Resources;

public sealed class CustomersTests(DatabaseFixture fixture) : IntegrationTest(fixture)
{
    private const string FullBody =
        """
        {"name":" Ana Fictícia ","email":" Ana@Example.COM ","zipCode":"01001-000","street":"Praça da Sé",
         "number":"100-A","city":"São Paulo","state":"sp"}
        """;

    [Fact]
    public async Task Create_OnlyNameAndEmail_StartsActiveWithoutAddressAtTheLocation()
    {
        var response = await Client.PostAsync("/customers", """{"name":"Ana Fictícia","email":"ana@example.com"}""");
        var created = response.ReadCreated<CustomerBody>();

        Assert.Equal(
            new CustomerBody(
                Id: created.Id,
                Name: "Ana Fictícia",
                Email: "ana@example.com",
                IsActive: true,
                ZipCode: null,
                Street: null,
                Number: null,
                City: null,
                State: null,
                CreatedAt: ManualClock.Start,
                UpdatedAt: null),
            created);
        Assert.Equal($"/api/v1/customers/{created.Id}", response.Location?.AbsolutePath);
        Assert.Equal(created, await Client.GetCustomerAsync(created.Id));
    }

    [Fact]
    public async Task Create_FullAddressWithTheProviderDown_IsNormalizedWithoutCallingIt()
    {
        var created = (await Client.PostAsync("/customers", FullBody)).ReadCreated<CustomerBody>();
        var stored = await Client.GetCustomerAsync(created.Id);

        Assert.Equal(created, stored);
        Assert.Equal(
            ("Ana Fictícia", "ana@example.com", "01001000", "Praça da Sé", "100-A", "São Paulo", "SP"),
            (stored.Name, stored.Email, stored.ZipCode, stored.Street, stored.Number, stored.City, stored.State));
        Assert.Empty(Api.AddressProvider.RequestedUris);
    }

    [Theory]
    [InlineData("""{"email":"ana@example.com"}""", "name")]
    [InlineData("""{"name":" ","email":"ana@example.com"}""", "name")]
    [InlineData("""{"name":"Ana"}""", "email")]
    [InlineData("""{"name":"Ana","email":"a@b@example.com"}""", "email")]
    [InlineData("""{"name":"Ana","email":"ana@example.com","zipCode":"0100-1000"}""", "zipCode")]
    [InlineData("""{"name":"Ana","email":"ana@example.com","state":"XX"}""", "state")]
    [InlineData("""{"name":"Ana","email":"ana@example.com","number":100}""", "number")]
    [InlineData("""{"name":"Ana","email":"ana@example.com","address":{}}""", "address")]
    public async Task CreateAndUpdate_InvalidBody_AreRejectedWithoutEffect(string body, string field)
    {
        var customer = await Client.CreateCustomerAsync();

        await AssertInvalidAsync(field, () => Client.PostAsync("/customers", body));
        await AssertInvalidAsync(field, () => Client.PutAsync($"/customers/{customer.Id}", body));
    }

    [Theory]
    [InlineData("name", 201)]
    [InlineData("email", 255)]
    [InlineData("street", 201)]
    [InlineData("number", 21)]
    [InlineData("city", 101)]
    public async Task Create_TextAboveTheLimit_IsRejectedWithoutEffect(string field, int length)
    {
        var body = new Dictionary<string, string>
        {
            ["name"] = "Ana",
            ["email"] = "ana@example.com",
            [field] = field == "email" ? $"{new string('a', length - 12)}@example.com" : new string('a', length)
        };

        await AssertInvalidAsync(field, () => Client.PostAsync("/customers", body));
    }

    [Theory]
    [InlineData("ana@example.com", true)]
    [InlineData("ANA@Example.com", true)]
    [InlineData("ana@example.com", false)]
    public async Task Create_ExistingEmail_IsConflictWithoutEffect(string email, bool isActive)
    {
        await Client.CreateCustomerAsync(email: "ana@example.com", isActive: isActive);

        await AssertRejectedAsync(
            409,
            "duplicate_email",
            () => Client.PostAsync("/customers", new { name = "Outra", email }));
    }

    [Fact]
    public async Task Update_InactiveCustomerWithoutAddress_ClearsItAndPreservesTheRest()
    {
        var created = (await Client.PostAsync("/customers", FullBody)).ReadCreated<CustomerBody>();
        var customer = await Client.ChangeCustomerStatusAsync(created.Id, false);

        Api.Clock.Now = ManualClock.Start.AddHours(1);

        var updated = (await Client.PutAsync($"/customers/{customer.Id}", new { name = "Bia", email = "bia@example.com" }))
            .ReadOk<CustomerBody>();

        Assert.Equal(
            new CustomerBody(
                Id: customer.Id,
                Name: "Bia",
                Email: "bia@example.com",
                IsActive: false,
                ZipCode: null,
                Street: null,
                Number: null,
                City: null,
                State: null,
                CreatedAt: ManualClock.Start,
                UpdatedAt: ManualClock.Start.AddHours(1)),
            updated);
        Assert.Equal(updated, await Client.GetCustomerAsync(customer.Id));
    }

    [Fact]
    public async Task Update_EmailOfAnotherCustomer_IsConflictWithoutEffect()
    {
        await Client.CreateCustomerAsync(email: "ana@example.com");
        var customer = await Client.CreateCustomerAsync(email: "bia@example.com");

        await AssertRejectedAsync(
            409,
            "duplicate_email",
            () => Client.PutAsync($"/customers/{customer.Id}", new { name = "Bia", email = "ANA@example.com" }));
    }

    [Fact]
    public async Task ChangeStatus_WithPendingOrder_ChangesOnlyTheCustomer()
    {
        var customer = await Client.CreateCustomerAsync();
        var product = await Client.CreateProductAsync();
        var order = await Client.CreateOrderAsync(customer.Id, (product.Id, 1));

        Api.Clock.Now = ManualClock.Start.AddHours(1);

        var inactive = await Client.ChangeCustomerStatusAsync(customer.Id, false);

        Assert.Equal(customer with { IsActive = false, UpdatedAt = ManualClock.Start.AddHours(1) }, inactive);
        Assert.Equal(inactive, await Client.GetCustomerAsync(customer.Id));
        Assert.Equivalent(order, await Client.GetOrderAsync(order.Id), strict: true);
    }

    [Fact]
    public async Task ChangeStatus_CurrentValue_WritesNothing()
    {
        var customer = await Client.CreateCustomerAsync(isActive: false);
        var before = await Database.CaptureAsync();

        Api.Clock.Now = ManualClock.Start.AddHours(1);

        Assert.Equal(customer, await Client.ChangeCustomerStatusAsync(customer.Id, false));
        Assert.Equal(before, await Database.CaptureAsync());
    }

    [Theory]
    [InlineData("""{}""")]
    [InlineData("""{"isActive":"false"}""")]
    public async Task ChangeStatus_InvalidBody_IsRejectedWithoutEffect(string body)
    {
        var customer = await Client.CreateCustomerAsync();

        await AssertInvalidAsync("isActive", () => Client.PatchAsync($"/customers/{customer.Id}/status", body));
    }

    [Theory]
    [InlineData("0")]
    [InlineData("-1")]
    [InlineData("9223372036854775807")]
    public async Task AnyOperation_MissingCustomer_IsNotFound(string id)
    {
        var body = new { name = "Ana", email = "ana@example.com" };

        await AssertRejectedAsync(404, "customer_not_found", () => Client.GetAsync($"/customers/{id}"));
        await AssertRejectedAsync(404, "customer_not_found", () => Client.PutAsync($"/customers/{id}", body));
        await AssertRejectedAsync(404, "customer_not_found", () => Client.GetAsync($"/customers/{id}/orders"));
        await AssertRejectedAsync(
            404,
            "customer_not_found",
            () => Client.PatchAsync($"/customers/{id}/status", new { isActive = false }));
    }

    [Theory]
    [InlineData("", "ana@example.com,mariana@example.com,bia@example.com")]
    [InlineData("?name=ANA", "ana@example.com,mariana@example.com")]
    [InlineData("?isActive=false", "mariana@example.com")]
    [InlineData("?name=ana&isActive=true", "ana@example.com")]
    [InlineData("?name=%25", "")]
    public async Task List_AnyFilter_ReturnsOnlyTheMatches(string query, string expectedEmails)
    {
        await Client.CreateCustomerAsync(email: "ana@example.com", name: "Ana");
        await Client.CreateCustomerAsync(email: "mariana@example.com", name: "Mariana", isActive: false);
        await Client.CreateCustomerAsync(email: "bia@example.com", name: "Bia");

        var list = await Client.GetOkAsync<ListBody<CustomerBody>>($"/customers{query}");

        Assert.Equal(expectedEmails, string.Join(',', list.Items.Select(customer => customer.Email)));
        Assert.Equal(list.Items.Count, list.TotalItems);
    }

    [Fact]
    public async Task ListOrders_ActiveInactiveAndWithoutOrders_ReturnsOnlyTheirOwn()
    {
        var product = await Client.CreateProductAsync();
        var active = await Client.CreateCustomerAsync();
        var inactive = await Client.CreateCustomerAsync();
        var withoutOrders = await Client.CreateCustomerAsync();
        var first = await Client.CreateOrderAsync(active.Id, (product.Id, 1));
        var second = await Client.CreateOrderAsync(inactive.Id, (product.Id, 2));

        await Client.ChangeCustomerStatusAsync(inactive.Id, false);

        Assert.Equal([first.Id], await OrderIdsOfAsync(active.Id));
        Assert.Equal([second.Id], await OrderIdsOfAsync(inactive.Id));
        Assert.Empty(await OrderIdsOfAsync(withoutOrders.Id));
    }

    private async Task<long[]> OrderIdsOfAsync(long customerId)
    {
        var list = await Client.GetOkAsync<ListBody<OrderSummaryBody>>($"/customers/{customerId}/orders");

        Assert.Equal(list.Items.Count, list.TotalItems);
        Assert.All(list.Items, order => Assert.Equal(customerId, order.CustomerId));

        return list.Items.Select(order => order.Id).ToArray();
    }
}
