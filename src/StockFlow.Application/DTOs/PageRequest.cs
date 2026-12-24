namespace StockFlow.Application.DTOs;

public sealed record PageRequest(int Page, int PageSize)
{
    public const int DefaultPage = 1;
    public const int DefaultPageSize = 20;
    public const int MaxPageSize = 100;
    public const int MaxPage = 1_000_000;

    public int Skip => (Page - 1) * PageSize;
}
