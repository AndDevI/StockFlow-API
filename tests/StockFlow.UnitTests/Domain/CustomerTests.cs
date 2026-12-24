using StockFlow.Domain.Entities;
using StockFlow.UnitTests.Support;

namespace StockFlow.UnitTests.Domain;

public sealed class CustomerTests
{
    [Fact]
    public void Create_ValidDetails_StartsActive()
    {
        var customer = Customer.Create(
            TestData.NewCustomerDetails(zipCode: "01001-000", street: "Rua A", number: "1", city: "São Paulo", state: "sp"),
            TestData.CreatedAt);

        Assert.Equal("Cliente Fictício", customer.Name);
        Assert.Equal("cliente@example.com", customer.Email);
        Assert.True(customer.IsActive);
        Assert.Equal("01001000", customer.ZipCode);
        Assert.Equal("Rua A", customer.Street);
        Assert.Equal("1", customer.Number);
        Assert.Equal("São Paulo", customer.City);
        Assert.Equal("SP", customer.State);
        Assert.Equal(TestData.CreatedAt, customer.CreatedAt);
        Assert.Null(customer.UpdatedAt);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ChangeDetails_WithoutAddress_ClearsAddressAndPreservesTheRest(bool isActive)
    {
        var customer = Customer.Create(
            TestData.NewCustomerDetails(zipCode: "01001-000", street: "Rua A", number: "1", city: "São Paulo", state: "SP"),
            TestData.CreatedAt).WithId(7);
        customer.ChangeStatus(isActive, TestData.CreatedAt);

        customer.ChangeDetails(
            TestData.NewCustomerDetails(name: "Outro Nome", email: "outro@example.com"),
            TestData.Later);

        Assert.Equal("Outro Nome", customer.Name);
        Assert.Equal("outro@example.com", customer.Email);
        Assert.Null(customer.ZipCode);
        Assert.Null(customer.Street);
        Assert.Null(customer.Number);
        Assert.Null(customer.City);
        Assert.Null(customer.State);
        Assert.Equal(TestData.Later, customer.UpdatedAt);
        Assert.Equal(7, customer.Id);
        Assert.Equal(isActive, customer.IsActive);
        Assert.Equal(TestData.CreatedAt, customer.CreatedAt);
    }

    [Fact]
    public void ChangeStatus_OppositeValue_ChangesStatusAndUpdatedAt()
    {
        var customer = TestData.NewCustomer();

        Assert.True(customer.ChangeStatus(false, TestData.Later));

        Assert.False(customer.IsActive);
        Assert.Equal(TestData.Later, customer.UpdatedAt);

        Assert.True(customer.ChangeStatus(true, TestData.MuchLater));

        Assert.True(customer.IsActive);
        Assert.Equal(TestData.MuchLater, customer.UpdatedAt);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ChangeStatus_CurrentValue_ChangesNothing(bool isActive)
    {
        var customer = TestData.NewCustomer(isActive: isActive);
        var before = Snapshot.Of(customer);

        Assert.False(customer.ChangeStatus(isActive, TestData.Later));

        Assert.Equal(before, Snapshot.Of(customer));
    }
}
