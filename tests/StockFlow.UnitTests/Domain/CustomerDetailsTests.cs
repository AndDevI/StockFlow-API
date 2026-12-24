using StockFlow.Domain.Entities;
using StockFlow.UnitTests.Support;

namespace StockFlow.UnitTests.Domain;

public sealed class CustomerDetailsTests
{
    [Fact]
    public void Create_OnlyNameAndEmail_LeavesAddressNull()
    {
        var details = TestData.NewCustomerDetails(name: "  Cliente Fictício  ", email: " Ana@Example.COM ");

        Assert.Equal("Cliente Fictício", details.Name);
        Assert.Equal("ana@example.com", details.Email);
        Assert.Null(details.ZipCode);
        Assert.Null(details.Street);
        Assert.Null(details.Number);
        Assert.Null(details.City);
        Assert.Null(details.State);
    }

    [Fact]
    public void Create_FullAddress_IsNormalized()
    {
        var details = TestData.NewCustomerDetails(
            zipCode: " 01001-000 ",
            street: " Rua Fictícia ",
            number: " 10-A ",
            city: " São Paulo ",
            state: " sp ");

        Assert.Equal("01001000", details.ZipCode);
        Assert.Equal("Rua Fictícia", details.Street);
        Assert.Equal("10-A", details.Number);
        Assert.Equal("São Paulo", details.City);
        Assert.Equal("SP", details.State);
    }

    [Fact]
    public void Create_BlankAddressFields_BecomeNull()
    {
        var details = TestData.NewCustomerDetails(zipCode: " ", street: "", number: " ", city: "", state: " ");

        Assert.Null(details.ZipCode);
        Assert.Null(details.Street);
        Assert.Null(details.Number);
        Assert.Null(details.City);
        Assert.Null(details.State);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Create_MissingName_IsRejected(string? name)
    {
        Rejection.Validation("name", () => TestData.NewCustomerDetails(name: name));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("abc")]
    [InlineData("@")]
    [InlineData("a@")]
    [InlineData("@example.com")]
    [InlineData("a@b@example.com")]
    [InlineData("a b@example.com")]
    [InlineData("a@b\texample.com")]
    public void Create_InvalidEmail_IsRejected(string? email)
    {
        Rejection.Validation("email", () => TestData.NewCustomerDetails(email: email));
    }

    [Theory]
    [InlineData("0100100")]
    [InlineData("0100-1000")]
    [InlineData("abcdefgh")]
    public void Create_InvalidZipCode_IsRejected(string zipCode)
    {
        Rejection.Validation("zipCode", () => TestData.NewCustomerDetails(zipCode: zipCode));
    }

    [Theory]
    [InlineData("XX")]
    [InlineData("SPO")]
    [InlineData("S")]
    public void Create_InvalidState_IsRejected(string state)
    {
        Rejection.Validation("state", () => TestData.NewCustomerDetails(state: state));
    }

    [Fact]
    public void Create_EveryBrazilianState_IsAccepted()
    {
        string[] states =
        [
            "AC", "AL", "AP", "AM", "BA", "CE", "DF", "ES", "GO", "MA", "MT", "MS", "MG", "PA",
            "PB", "PR", "PE", "PI", "RJ", "RN", "RS", "RO", "RR", "SC", "SP", "SE", "TO"
        ];

        Assert.Equal(27, states.Distinct().Count());
        Assert.All(states, state => Assert.Equal(state, TestData.NewCustomerDetails(state: state).State));
    }

    [Fact]
    public void Create_TextLengths_AreLimitedAfterTrim()
    {
        const string domain = "@example.com";
        var name = new string('n', 200);
        var email = new string('e', 254 - domain.Length) + domain;
        var street = new string('s', 200);
        var number = new string('1', 20);
        var city = new string('c', 100);

        var details = TestData.NewCustomerDetails(
            name: $" {name} ",
            email: $" {email} ",
            street: $" {street} ",
            number: $" {number} ",
            city: $" {city} ");

        Assert.Equal(name, details.Name);
        Assert.Equal(email, details.Email);
        Assert.Equal(street, details.Street);
        Assert.Equal(number, details.Number);
        Assert.Equal(city, details.City);
        Rejection.Validation("name", () => TestData.NewCustomerDetails(name: name + "n"));
        Rejection.Validation("email", () => TestData.NewCustomerDetails(email: "e" + email));
        Rejection.Validation("street", () => TestData.NewCustomerDetails(street: street + "s"));
        Rejection.Validation("number", () => TestData.NewCustomerDetails(number: number + "1"));
        Rejection.Validation("city", () => TestData.NewCustomerDetails(city: city + "c"));
    }
}
