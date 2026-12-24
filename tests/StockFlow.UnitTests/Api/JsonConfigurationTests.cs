using System.Text.Json;
using StockFlow.Api.Configuration;
using StockFlow.Api.Contracts;
using StockFlow.Domain.Enums;

namespace StockFlow.UnitTests.Api;

public sealed class JsonConfigurationTests
{
    private readonly JsonSerializerOptions _options = new(JsonSerializerDefaults.Web);

    public JsonConfigurationTests()
    {
        JsonConfiguration.Apply(_options);
    }

    [Theory]
    [InlineData("""{ "sku": "A", "stockQuantity": 50 }""")]
    [InlineData("""{ "sku": "A", "sku": "B" }""")]
    [InlineData("""{ "sku": "A", "SKU": "B" }""")]
    [InlineData("""{ "unitPrice": "10.00" }""")]
    [InlineData("""{ "unitPrice": 1e400 }""")]
    [InlineData("""{ "sku": 10 }""")]
    public void Deserialize_LooseProduct_IsRejected(string json) =>
        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<ProductRequest>(json, _options));

    [Theory]
    [InlineData("1")]
    [InlineData("0")]
    [InlineData("\"0\"")]
    [InlineData("\"1\"")]
    [InlineData("\"xpto\"")]
    [InlineData("\"\"")]
    [InlineData("true")]
    public void Deserialize_EnumOutsideTheNames_IsRejected(string value) =>
        Assert.Throws<JsonException>(() =>
            JsonSerializer.Deserialize<CreateStockMovementRequest>($$"""{ "type": {{value}} }""", _options));

    [Theory]
    [InlineData("1.5")]
    [InlineData("2147483648")]
    [InlineData("\"2\"")]
    public void Deserialize_QuantityOutsideTheInteger_IsRejected(string value) =>
        Assert.Throws<JsonException>(() =>
            JsonSerializer.Deserialize<CreateStockMovementRequest>($$"""{ "quantity": {{value}} }""", _options));

    [Fact]
    public void Serialize_Enum_IsCamelCaseText()
    {
        Assert.Equal("\"manualIn\"", JsonSerializer.Serialize(StockMovementType.ManualIn, _options));
        Assert.Equal("\"pending\"", JsonSerializer.Serialize(OrderStatus.Pending, _options));
    }

    [Fact]
    public void Serialize_NullField_IsKept() =>
        Assert.Contains("\"description\":null", JsonSerializer.Serialize(new ProductRequest(), _options), StringComparison.Ordinal);
}
