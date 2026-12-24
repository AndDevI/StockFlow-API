using System.ComponentModel.DataAnnotations;
using StockFlow.Api.Contracts;
using StockFlow.Application.DTOs;
using StockFlow.Domain.Enums;
using StockFlow.UnitTests.Support;

namespace StockFlow.UnitTests.Api;

public sealed class ContractsTests
{
    [Fact]
    public void EmptyBodies_EveryRequiredField_IsReported()
    {
        Assert.Equal(["Name", "Sku", "UnitPrice"], InvalidMembersOf(new ProductRequest()));
        Assert.Equal(["Email", "Name"], InvalidMembersOf(new CustomerRequest()));
        Assert.Equal(["IsActive"], InvalidMembersOf(new ChangeStatusRequest()));
        Assert.Equal(["CustomerId", "Items"], InvalidMembersOf(new CreateOrderRequest()));
        Assert.Equal(["ProductId", "Quantity"], InvalidMembersOf(new CreateOrderItemRequest()));
        Assert.Equal(["ProductId", "Quantity", "Reason", "Type"], InvalidMembersOf(new CreateStockMovementRequest()));
    }

    [Fact]
    public void CreateOrderRequest_NullItem_IsRejected()
    {
        var request = new CreateOrderRequest
        {
            CustomerId = 1,
            Items = [new CreateOrderItemRequest { ProductId = 1, Quantity = 1 }, null]
        };

        Assert.Equal(["Items"], InvalidMembersOf(request));
    }

    [Theory]
    [InlineData(-1, false)]
    [InlineData(0, false)]
    [InlineData(1, true)]
    [InlineData(long.MaxValue, true)]
    public void Ids_OnlyPositiveValues_AreAccepted(long id, bool isValid)
    {
        object[] models =
        [
            new CreateOrderRequest { CustomerId = id, Items = [] },
            new CreateOrderItemRequest { ProductId = id, Quantity = 1 },
            new CreateStockMovementRequest
            {
                ProductId = id,
                Quantity = 1,
                Type = StockMovementType.ManualIn,
                Reason = "Ajuste"
            },
            new ListOrdersQuery { CustomerId = id },
            new ListStockMovementsQuery { ProductId = id }
        ];

        Assert.All(models, model => Assert.Equal(isValid, InvalidMembersOf(model).Count == 0));
    }

    [Theory]
    [InlineData(1, 1, true)]
    [InlineData(1_000_000, 100, true)]
    [InlineData(0, 20, false)]
    [InlineData(1_000_001, 20, false)]
    [InlineData(1, 0, false)]
    [InlineData(1, 101, false)]
    public void Pagination_OutsideTheLimits_IsRejected(int page, int pageSize, bool isValid) =>
        Assert.Equal(isValid, InvalidMembersOf(new PaginationQuery { Page = page, PageSize = pageSize }).Count == 0);

    [Fact]
    public void Pagination_Absent_UsesTheDefaults() =>
        Assert.Equal(new PageRequest(1, 20), new PaginationQuery().ToPageRequest());

    [Fact]
    public void DateRange_OnlyInverted_IsRejected()
    {
        var instant = TestData.CreatedAt;

        Assert.Equal(["From"], InvalidMembersOf(new ListOrdersQuery { From = instant.AddTicks(1), To = instant }));
        Assert.Empty(InvalidMembersOf(new ListOrdersQuery { From = instant, To = instant }));
        Assert.Empty(InvalidMembersOf(new ListOrdersQuery { From = instant }));
        Assert.Empty(InvalidMembersOf(new ListOrdersQuery { To = instant }));
    }

    [Fact]
    public void TextFilters_AreMeasuredAfterTrimAndBlankMeansAbsent()
    {
        Assert.Equal(new ProductFilter(null, null, null), new ListProductsQuery { Name = "  ", Sku = "" }.ToFilter());
        Assert.Equal(new CustomerFilter("ana", true), new ListCustomersQuery { Name = " ana ", IsActive = true }.ToFilter());
        Assert.Empty(InvalidMembersOf(new ListProductsQuery { Name = $" {new string('a', 200)} " }));
        Assert.Equal(["Name"], InvalidMembersOf(new ListProductsQuery { Name = new string('a', 201) }));
        Assert.Equal(["Sku"], InvalidMembersOf(new ListProductsQuery { Sku = new string('a', 51) }));
        Assert.Equal(["Name"], InvalidMembersOf(new ListCustomersQuery { Name = new string('a', 201) }));
    }

    private static List<string> InvalidMembersOf(object model)
    {
        var results = new List<ValidationResult>();

        Validator.TryValidateObject(model, new ValidationContext(model), results, validateAllProperties: true);

        Assert.All(results, result => Assert.DoesNotContain("The ", result.ErrorMessage, StringComparison.Ordinal));

        return results.SelectMany(result => result.MemberNames).Order(StringComparer.Ordinal).ToList();
    }
}
