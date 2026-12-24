namespace StockFlow.Infrastructure.Persistence;

public static class DatabaseNames
{
    public const string RowVersion = "RowVersion";
    public const string UniqueProductSku = "UX_Products_Sku";
    public const string UniqueCustomerEmail = "UX_Customers_Email";
    public const string UniqueOrderItemProduct = "UX_OrderItems_OrderId_ProductId";
    public const string UniqueOrderMovement = "UX_StockMovements_OrderId_ProductId_Type";
}
