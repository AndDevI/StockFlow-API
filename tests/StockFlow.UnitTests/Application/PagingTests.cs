using StockFlow.Application.DTOs;

namespace StockFlow.UnitTests.Application;

public sealed class PagingTests
{
    [Theory]
    [InlineData(1, 20, 0)]
    [InlineData(3, 20, 40)]
    [InlineData(PageRequest.MaxPage, PageRequest.MaxPageSize, 99_999_900)]
    public void Skip_AnyAllowedPage_DoesNotOverflow(int page, int pageSize, int expected)
    {
        Assert.Equal(expected, new PageRequest(page, pageSize).Skip);
    }

    [Theory]
    [InlineData(0, 20, 0)]
    [InlineData(1, 20, 1)]
    [InlineData(20, 20, 1)]
    [InlineData(21, 20, 2)]
    [InlineData(45, 20, 3)]
    [InlineData(int.MaxValue, 1, int.MaxValue)]
    [InlineData(int.MaxValue, 100, 21_474_837)]
    public void TotalPages_AnyTotal_IsRoundedUp(int totalItems, int pageSize, int expected)
    {
        Assert.Equal(expected, new PagedResult<int>([], 1, pageSize, totalItems).TotalPages);
    }
}
