using StockFlow.Domain.Entities;
using StockFlow.UnitTests.Support;

namespace StockFlow.UnitTests.Domain;

public sealed class ProductDetailsTests
{
    public static TheoryData<string, decimal> InvalidPrices => ForEachCulture(
        0m,
        -0.01m,
        -1m,
        0.001m,
        0.009m,
        10.001m,
        9999999999999999.991m,
        10000000000000000.00m,
        decimal.MaxValue);

    public static TheoryData<string, decimal> ValidPrices => ForEachCulture(
        0.01m,
        10.000m,
        2500.00m,
        9999999999999999.99m);

    [Fact]
    public void Create_ValidData_TrimsTextAndNormalizesSku()
    {
        var details = ProductDetails.Create(" note-001 ", "  Notebook  ", "  Uso administrativo  ", 2500.00m);

        Assert.Equal("NOTE-001", details.Sku);
        Assert.Equal("Notebook", details.Name);
        Assert.Equal("Uso administrativo", details.Description);
        Assert.Equal(2500.00m, details.UnitPrice);
    }

    [Theory]
    [InlineData("en-US")]
    [InlineData("pt-BR")]
    [InlineData("tr-TR")]
    public void NormalizeSku_AnyCulture_UsesInvariantUppercase(string culture)
    {
        using var scope = new CultureScope(culture);

        Assert.Equal("MINI-01", ProductDetails.NormalizeSku(" mini-01 "));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("A B")]
    [InlineData("AÇO")]
    [InlineData("A/B")]
    [InlineData("A\nB")]
    [InlineData("SKU\u0661")]
    public void Create_InvalidSku_IsRejected(string? sku)
    {
        Rejection.Validation("sku", () => TestData.NewProductDetails(sku: sku));
    }

    [Fact]
    public void Create_SkuWithEveryAllowedSymbol_IsAccepted()
    {
        Assert.Equal("AZ09._-", TestData.NewProductDetails(sku: "az09._-").Sku);
    }

    [Fact]
    public void Create_SkuLength_IsLimitedAfterTrim()
    {
        var limit = new string('A', 50);

        Assert.Equal(limit, TestData.NewProductDetails(sku: $"  {limit}  ").Sku);
        Rejection.Validation("sku", () => TestData.NewProductDetails(sku: limit + "A"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Create_MissingName_IsRejected(string? name)
    {
        Rejection.Validation("name", () => TestData.NewProductDetails(name: name));
    }

    [Fact]
    public void Create_NameLength_IsLimitedAfterTrim()
    {
        var limit = new string('n', 200);

        Assert.Equal(limit, TestData.NewProductDetails(name: $"  {limit}  ").Name);
        Rejection.Validation("name", () => TestData.NewProductDetails(name: limit + "n"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Create_BlankDescription_BecomesNull(string? description)
    {
        Assert.Null(TestData.NewProductDetails(description: description).Description);
    }

    [Fact]
    public void Create_DescriptionLength_IsLimitedAfterTrim()
    {
        var limit = new string('d', 1000);

        Assert.Equal(limit, TestData.NewProductDetails(description: $"  {limit}  ").Description);
        Rejection.Validation("description", () => TestData.NewProductDetails(description: limit + "d"));
    }

    [Theory]
    [MemberData(nameof(InvalidPrices))]
    public void Create_InvalidPrice_IsRejectedWithoutRounding(string culture, decimal unitPrice)
    {
        using var scope = new CultureScope(culture);

        Rejection.Validation("unitPrice", () => TestData.NewProductDetails(unitPrice: unitPrice));
    }

    [Theory]
    [MemberData(nameof(ValidPrices))]
    public void Create_ValidPrice_KeepsExactValue(string culture, decimal unitPrice)
    {
        using var scope = new CultureScope(culture);

        Assert.Equal(unitPrice, TestData.NewProductDetails(unitPrice: unitPrice).UnitPrice);
    }

    private static TheoryData<string, decimal> ForEachCulture(params decimal[] prices)
    {
        var data = new TheoryData<string, decimal>();

        foreach (var price in prices)
        {
            data.Add("en-US", price);
            data.Add("pt-BR", price);
        }

        return data;
    }
}
