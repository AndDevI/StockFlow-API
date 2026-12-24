using StockFlow.Domain.Validation;
using StockFlow.UnitTests.Support;

namespace StockFlow.UnitTests.Domain;

public sealed class ZipCodeRulesTests
{
    [Theory]
    [InlineData("01001000")]
    [InlineData("01001-000")]
    [InlineData("  01001-000  ")]
    public void Normalize_AcceptedFormat_ReturnsEightDigits(string value)
    {
        Assert.Equal("01001000", ZipCodeRules.Normalize(value));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("0100100")]
    [InlineData("010010000")]
    [InlineData("0100-1000")]
    [InlineData("01001--00")]
    [InlineData("01001-00")]
    [InlineData("01001 000")]
    [InlineData("01001-00a")]
    [InlineData("abcdefgh")]
    [InlineData("01001000\n")]
    [InlineData("../01001")]
    [InlineData("01001000@host")]
    [InlineData("\u0660\u0661\u0660\u0660\u0661\u0660\u0660\u0660")]
    public void Normalize_InvalidFormat_IsRejected(string? value)
    {
        Rejection.Validation("zipCode", () => ZipCodeRules.Normalize(value));
    }
}
