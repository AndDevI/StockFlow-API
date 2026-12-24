namespace StockFlow.Application.Exceptions;

public static class ApplicationErrorCodes
{
    public const string ProductNotFound = "product_not_found";
    public const string CustomerNotFound = "customer_not_found";
    public const string OrderNotFound = "order_not_found";
    public const string StockMovementNotFound = "stock_movement_not_found";
    public const string ZipCodeNotFound = "zip_code_not_found";
    public const string DuplicateSku = "duplicate_sku";
    public const string DuplicateEmail = "duplicate_email";
    public const string ConcurrencyConflict = "concurrency_conflict";
    public const string AddressProviderError = "address_provider_error";
    public const string AddressProviderTimeout = "address_provider_timeout";
}
