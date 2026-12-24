namespace StockFlow.Domain.Exceptions;

public static class DomainErrorCodes
{
    public const string ValidationError = "validation_error";
    public const string OrderTotalOverflow = "order_total_overflow";
    public const string ProductInactive = "product_inactive";
    public const string CustomerInactive = "customer_inactive";
    public const string InsufficientStock = "insufficient_stock";
    public const string StockLimitExceeded = "stock_limit_exceeded";
    public const string InvalidOrderState = "invalid_order_state";
}
