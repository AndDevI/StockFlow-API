using StockFlow.IntegrationTests.Support;

namespace StockFlow.IntegrationTests.Resources;

public sealed class ProductsTests(DatabaseFixture fixture) : IntegrationTest(fixture)
{
    private const string ValidBody = """{"sku":"NOTE-001","name":"Notebook","description":null,"unitPrice":10.00}""";

    [Fact]
    public async Task Create_ValidProduct_StartsActiveWithoutStockAtTheLocation()
    {
        var response = await Client.PostAsync(
            "/products",
            """{"sku":" note-001 ","name":" Notebook ","description":"Uso administrativo","unitPrice":2500.00}""");
        var created = response.ReadCreated<ProductBody>();

        Assert.Equal(
            new ProductBody(
                Id: created.Id,
                Sku: "NOTE-001",
                Name: "Notebook",
                Description: "Uso administrativo",
                UnitPrice: 2500.00m,
                StockQuantity: 0,
                IsActive: true,
                CreatedAt: ManualClock.Start,
                UpdatedAt: null),
            created);
        Assert.Equal($"/api/v1/products/{created.Id}", response.Location?.AbsolutePath);
        Assert.Equal(created, await Client.GetProductAsync(created.Id));
        Assert.Contains("\"updatedAt\":null", response.Text, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("0.01", "0.01")]
    [InlineData("10.000", "10.00")]
    [InlineData("9999999999999999.99", "9999999999999999.99")]
    public async Task Create_PriceWithinTheLimits_IsStoredExactly(string sent, string stored)
    {
        var created = (await Client.PostAsync("/products", $$"""{"sku":"A","name":"Item","unitPrice":{{sent}}}"""))
            .ReadCreated<ProductBody>();
        var expected = decimal.Parse(stored, System.Globalization.CultureInfo.InvariantCulture);

        Assert.Equal(expected, created.UnitPrice);
        Assert.Equal(expected, (await Client.GetProductAsync(created.Id)).UnitPrice);
    }

    [Theory]
    [InlineData("""{"name":"Notebook","unitPrice":10}""", "sku")]
    [InlineData("""{"sku":null,"name":"Notebook","unitPrice":10}""", "sku")]
    [InlineData("""{"sku":"A B","name":"Notebook","unitPrice":10}""", "sku")]
    [InlineData("""{"sku":"A","name":"   ","unitPrice":10}""", "name")]
    [InlineData("""{"sku":"A","name":"Notebook"}""", "unitPrice")]
    [InlineData("""{"sku":"A","name":"Notebook","unitPrice":0}""", "unitPrice")]
    [InlineData("""{"sku":"A","name":"Notebook","unitPrice":-1}""", "unitPrice")]
    [InlineData("""{"sku":"A","name":"Notebook","unitPrice":10.001}""", "unitPrice")]
    [InlineData("""{"sku":"A","name":"Notebook","unitPrice":10000000000000000.00}""", "unitPrice")]
    [InlineData("""{"sku":"A","name":"Notebook","unitPrice":"10"}""", "unitPrice")]
    [InlineData("""{"sku":"A","name":"Notebook","unitPrice":10,"stockQuantity":50}""", "stockQuantity")]
    [InlineData("""{"sku":"A","name":"Notebook","unitPrice":10,"isActive":false}""", "isActive")]
    public async Task CreateAndUpdate_InvalidBody_AreRejectedWithoutEffect(string body, string field)
    {
        var product = await Client.CreateProductAsync();

        await AssertInvalidAsync(field, () => Client.PostAsync("/products", body));
        await AssertInvalidAsync(field, () => Client.PutAsync($"/products/{product.Id}", body));
    }

    [Fact]
    public async Task Create_TextAboveTheLimits_IsRejectedWithoutEffect()
    {
        const decimal unitPrice = 10m;
        var name = new string('n', 201);
        var sku = new string('S', 51);
        var description = new string('d', 1001);

        await AssertInvalidAsync("sku", () => Client.PostAsync("/products", new { sku, name = "Item", unitPrice }));
        await AssertInvalidAsync("name", () => Client.PostAsync("/products", new { sku = "A", name, unitPrice }));
        await AssertInvalidAsync(
            "description",
            () => Client.PostAsync("/products", new { sku = "A", name = "Item", description, unitPrice }));
    }

    [Theory]
    [InlineData("NOTE-001", true)]
    [InlineData("note-001", true)]
    [InlineData("NOTE-001", false)]
    public async Task Create_ExistingSku_IsConflictWithoutEffect(string sku, bool isActive)
    {
        await Client.CreateProductAsync(sku: "NOTE-001", isActive: isActive);

        await AssertRejectedAsync(
            409,
            "duplicate_sku",
            () => Client.PostAsync("/products", new { sku, name = "Outro", unitPrice = 1m }));
    }

    [Theory]
    [InlineData("SKU-1")]
    [InlineData("SKU-NOVO")]
    public async Task Update_InactiveProductWithStock_ReplacesOnlyTheDetails(string sku)
    {
        var product = await Client.CreateProductAsync(sku: "SKU-1", stock: 7, isActive: false);

        Api.Clock.Now = ManualClock.Start.AddHours(1);

        var updated = (await Client.PutAsync($"/products/{product.Id}", new { sku, name = "Novo", unitPrice = 3.5m }))
            .ReadOk<ProductBody>();

        Assert.Equal(
            product with
            {
                Sku = sku,
                Name = "Novo",
                Description = null,
                UnitPrice = 3.5m,
                UpdatedAt = ManualClock.Start.AddHours(1)
            },
            updated);
        Assert.Equal(updated, await Client.GetProductAsync(product.Id));
    }

    [Fact]
    public async Task Update_SkuOfAnotherProduct_IsConflictWithoutEffect()
    {
        await Client.CreateProductAsync(sku: "NOTE-001");
        var product = await Client.CreateProductAsync(sku: "MOUSE-001");

        await AssertRejectedAsync(
            409,
            "duplicate_sku",
            () => Client.PutAsync($"/products/{product.Id}", new { sku = "note-001", name = "Mouse", unitPrice = 1m }));
    }

    [Fact]
    public async Task ChangeStatus_OppositeValue_ChangesOnlyStatusAndUpdatedAt()
    {
        var product = await Client.CreateProductAsync(stock: 3);

        Api.Clock.Now = ManualClock.Start.AddHours(1);

        var inactive = await Client.ChangeProductStatusAsync(product.Id, false);

        Assert.Equal(product with { IsActive = false, UpdatedAt = ManualClock.Start.AddHours(1) }, inactive);
        Assert.Equal(inactive, await Client.GetProductAsync(product.Id));
    }

    [Fact]
    public async Task ChangeStatus_CurrentValue_WritesNothing()
    {
        var product = await Client.CreateProductAsync();
        var before = await Database.CaptureAsync();

        Api.Clock.Now = ManualClock.Start.AddHours(1);

        Assert.Equal(product, await Client.ChangeProductStatusAsync(product.Id, true));
        Assert.Equal(before, await Database.CaptureAsync());
    }

    [Theory]
    [InlineData("""{}""")]
    [InlineData("""{"isActive":null}""")]
    [InlineData("""{"isActive":"false"}""")]
    [InlineData("""{"isActive":0}""")]
    public async Task ChangeStatus_InvalidBody_IsRejectedWithoutEffect(string body)
    {
        var product = await Client.CreateProductAsync();

        await AssertInvalidAsync("isActive", () => Client.PatchAsync($"/products/{product.Id}/status", body));
    }

    [Theory]
    [InlineData("0")]
    [InlineData("-1")]
    [InlineData("9223372036854775807")]
    public async Task AnyOperation_MissingProduct_IsNotFound(string id)
    {
        await AssertRejectedAsync(404, "product_not_found", () => Client.GetAsync($"/products/{id}"));
        await AssertRejectedAsync(404, "product_not_found", () => Client.PutAsync($"/products/{id}", ValidBody));
        await AssertRejectedAsync(
            404,
            "product_not_found",
            () => Client.PatchAsync($"/products/{id}/status", new { isActive = false }));
    }

    [Theory]
    [InlineData("", "NOTE-001,NOTE-002,MOUSE-001")]
    [InlineData("?name=note", "NOTE-001,NOTE-002")]
    [InlineData("?name=%20%20", "NOTE-001,NOTE-002,MOUSE-001")]
    [InlineData("?name=%25", "MOUSE-001")]
    [InlineData("?name=_", "")]
    [InlineData("?sku=note-001", "NOTE-001")]
    [InlineData("?sku=NOTE", "")]
    [InlineData("?isActive=true", "NOTE-001,MOUSE-001")]
    [InlineData("?isActive=false", "NOTE-002")]
    [InlineData("?name=note&isActive=true&sku=NOTE-001", "NOTE-001")]
    public async Task List_AnyFilter_ReturnsOnlyTheMatches(string query, string expectedSkus)
    {
        await Client.CreateProductAsync(sku: "NOTE-001", name: "Notebook");
        await Client.CreateProductAsync(sku: "NOTE-002", name: "Caderno Note", isActive: false);
        await Client.CreateProductAsync(sku: "MOUSE-001", name: "Mouse 100% óptico");

        var list = await Client.GetOkAsync<ListBody<ProductBody>>($"/products{query}");

        Assert.Equal(expectedSkus, string.Join(',', list.Items.Select(product => product.Sku)));
        Assert.Equal(list.Items.Count, list.TotalItems);
    }
}
