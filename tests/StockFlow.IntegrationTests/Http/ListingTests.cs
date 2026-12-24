using System.Text.Json;
using StockFlow.IntegrationTests.Support;

namespace StockFlow.IntegrationTests.Http;

public sealed class ListingTests(DatabaseFixture fixture) : IntegrationTest(fixture)
{
    public static TheoryData<string> EveryList =>
        new("/products", "/customers", "/orders", "/stock/movements", "/customers/{id}/orders");

    public static TheoryData<string> DatedLists => new("/orders", "/stock/movements");

    [Theory]
    [MemberData(nameof(EveryList))]
    public async Task List_WithoutParameters_UsesTheDefaults(string path)
    {
        var customer = await Client.CreateCustomerAsync();
        var list = await ListAsync(path, customer.Id);

        Assert.Equal((1, 20), (list.Page, list.PageSize));
        Assert.Equal(list.Items.Count, list.TotalItems);
        Assert.Equal(list.TotalItems == 0 ? 0 : 1, list.TotalPages);
    }

    [Fact]
    public async Task List_LastAndBeyondPages_KeepTheRealTotals()
    {
        for (var index = 0; index < 45; index++)
        {
            (await Client.PostAsync("/products", new { sku = $"SKU-{index}", name = "Item", unitPrice = 1m }))
                .ReadCreated<ProductBody>();
        }

        var last = await Client.GetOkAsync<ListBody<ProductBody>>("/products?page=3&pageSize=20");
        var beyond = await Client.GetOkAsync<ListBody<ProductBody>>("/products?page=4&pageSize=20");
        var farthest = await Client.GetOkAsync<ListBody<ProductBody>>("/products?page=1000000&pageSize=100");

        Assert.Equal((5, 3, 20, 45, 3), (last.Items.Count, last.Page, last.PageSize, last.TotalItems, last.TotalPages));
        Assert.Equal((0, 4, 45, 3), (beyond.Items.Count, beyond.Page, beyond.TotalItems, beyond.TotalPages));
        Assert.Equal((0, 45, 1), (farthest.Items.Count, farthest.TotalItems, farthest.TotalPages));
    }

    [Theory]
    [MemberData(nameof(EveryList))]
    public async Task List_RecordsWithTheSameDate_AppearOnceAcrossThePages(string path)
    {
        var customer = await Client.CreateCustomerAsync();
        var isAscending = path is "/products" or "/customers";

        for (var index = 0; index < 5; index++)
        {
            var product = await Client.CreateProductAsync(stock: 1);

            await Client.CreateCustomerAsync();
            await Client.CreateOrderAsync(customer.Id, (product.Id, 1));
        }

        var expected = (await ListAsync($"{path}?pageSize=100", customer.Id)).Items.Select(IdOf).ToList();
        var paged = new List<long>();

        for (var page = 1; page <= 3; page++)
        {
            paged.AddRange((await ListAsync($"{path}?page={page}&pageSize=2&sort=name", customer.Id)).Items.Select(IdOf));
        }

        Assert.InRange(expected.Count, 5, 6);
        Assert.Equal(expected, paged);
        Assert.Equal(isAscending ? expected.Order() : expected.OrderDescending(), expected);
    }

    [Theory]
    [MemberData(nameof(DatedLists))]
    public async Task List_DateRange_IncludesTheStartAndExcludesTheEnd(string path)
    {
        await CreateOrderAndMovementAsync();

        Assert.Equal(1, await CountAsync(path, "from=2026-01-10T12:00:00Z"));
        Assert.Equal(0, await CountAsync(path, "from=2026-01-10T12:00:00.0000001Z"));
        Assert.Equal(0, await CountAsync(path, "to=2026-01-10T12:00:00Z"));
        Assert.Equal(1, await CountAsync(path, "to=2026-01-10T12:00:00.0000001Z"));
        Assert.Equal(1, await CountAsync(path, "from=2026-01-10T12:00:00Z&to=2026-01-10T12:00:00.0000001Z"));
        Assert.Equal(0, await CountAsync(path, "from=2026-01-10T12:00:00Z&to=2026-01-10T12:00:00Z"));
    }

    [Theory]
    [MemberData(nameof(DatedLists))]
    public async Task List_EquivalentDates_GiveTheSameResult(string path)
    {
        await CreateOrderAndMovementAsync();

        foreach (var instant in new[] { "2026-01-10T12:00:00", "2026-01-10T12:00:00Z", "2026-01-10T09:00:00-03:00" })
        {
            Assert.Equal(1, await CountAsync(path, $"from={instant}"));
            Assert.Equal(0, await CountAsync(path, $"to={instant}"));
        }

        Assert.Equal(1, await CountAsync(path, "from=2026-01-10&to=2026-01-11"));
        Assert.Equal(1, await CountAsync(path, "from=2026-01-10T15:00:00%2B03:00"));
    }

    [Theory]
    [MemberData(nameof(EveryList))]
    public async Task List_InvalidPagination_IsRejected(string path)
    {
        var customer = await Client.CreateCustomerAsync();

        await AssertInvalidQueriesAsync(
            path.Replace("{id}", $"{customer.Id}", StringComparison.Ordinal),
            ("page", ["0", "-1", "abc", "1000001", "2147483647"]),
            ("pageSize", ["0", "-1", "101", "abc"]));
    }

    [Theory]
    [MemberData(nameof(DatedLists))]
    public async Task List_InvalidDates_AreRejected(string path)
    {
        await AssertInvalidQueriesAsync(
            path,
            ("from", ["abc", "32/01/2026", "01/02/2026", "2026-01-11&to=2026-01-10"]),
            ("to", ["abc", "2026-13-01"]));
    }

    [Fact]
    public async Task List_InvalidFilters_AreRejected()
    {
        await AssertInvalidQueriesAsync(
            "/products",
            ("isActive", ["abc", "1"]),
            ("name", [new string('n', 201)]),
            ("sku", [new string('s', 51)]));
        await AssertInvalidQueriesAsync("/customers", ("isActive", ["abc"]), ("name", [new string('n', 201)]));
        await AssertInvalidQueriesAsync(
            "/orders",
            ("status", ["1", "abc", "pending,confirmed"]),
            ("customerId", ["0", "-1", "abc", "0x1"]));
        await AssertInvalidQueriesAsync(
            "/stock/movements",
            ("type", ["1", "abc"]),
            ("productId", ["0", "-1", "abc"]));
    }

    [Theory]
    [InlineData("/products", "isActive=xpto", "isActive")]
    [InlineData("/customers", "isActive=xpto", "isActive")]
    [InlineData("/orders", "status=xpto", "status")]
    [InlineData("/stock/movements", "type=xpto", "type")]
    [InlineData("/customers/{id}/orders", "pageSize=101", "pageSize")]
    public async Task List_ParameterCalledQuery_KeepsTheValidation(string path, string invalid, string field)
    {
        var customer = await Client.CreateCustomerAsync();
        var target = path.Replace("{id}", $"{customer.Id}", StringComparison.Ordinal);

        foreach (var key in new[] { "query", "xpto" })
        {
            var problem = (await Client.GetAsync($"{target}?{key}=1&{invalid}")).ReadProblem(400, "validation_error");

            Assert.Equal(field, Assert.Single(problem.Errors.Keys));
        }
    }

    [Theory]
    [InlineData("/products", "sku=SKU-1")]
    [InlineData("/customers", "name=Procurado")]
    [InlineData("/orders", "status=canceled")]
    [InlineData("/stock/movements", "type=manualOut")]
    [InlineData("/customers/{id}/orders", "pageSize=1")]
    public async Task List_ParameterCalledQuery_KeepsTheFilters(string path, string filter)
    {
        var customer = await Client.CreateCustomerAsync(name: "Procurado");
        var product = await Client.CreateProductAsync(sku: "SKU-1", stock: 2);
        var canceled = await Client.CreateOrderAsync(customer.Id, (product.Id, 1));

        await Client.CreateCustomerAsync();
        await Client.CreateProductAsync(sku: "SKU-2");
        (await Client.MoveStockAsync(product.Id, "manualOut", 1)).ReadCreated<MovementBody>();
        (await Client.CancelAsync(canceled.Id)).ReadOk<OrderBody>();
        await Client.CreateOrderAsync(customer.Id, (product.Id, 1));

        foreach (var key in new[] { "query", "xpto" })
        {
            Assert.Single((await ListAsync($"{path}?{key}=1&{filter}", customer.Id)).Items);
        }
    }

    private static long IdOf(JsonElement item) => item.GetProperty("id").GetInt64();

    private async Task CreateOrderAndMovementAsync()
    {
        var customer = await Client.CreateCustomerAsync();
        var product = await Client.CreateProductAsync(stock: 1);

        await Client.CreateOrderAsync(customer.Id, (product.Id, 1));
    }

    private Task<ListBody<JsonElement>> ListAsync(string path, long customerId) =>
        Client.GetOkAsync<ListBody<JsonElement>>(path.Replace("{id}", $"{customerId}", StringComparison.Ordinal));

    private async Task<int> CountAsync(string path, string query)
    {
        var list = await Client.GetOkAsync<ListBody<JsonElement>>($"{path}?{query}");

        Assert.Equal(list.Items.Count, list.TotalItems);

        return list.TotalItems;
    }

    private async Task AssertInvalidQueriesAsync(string path, params (string Parameter, string[] Values)[] cases)
    {
        foreach (var (parameter, value) in cases.SelectMany(item => item.Values.Select(value => (item.Parameter, value))))
        {
            var problem = (await Client.GetAsync($"{path}?{parameter}={value}")).ReadProblem(400, "validation_error");

            Assert.Equal(parameter, Assert.Single(problem.Errors.Keys));
        }
    }
}
