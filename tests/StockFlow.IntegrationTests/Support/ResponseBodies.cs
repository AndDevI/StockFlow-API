namespace StockFlow.IntegrationTests.Support;

internal sealed record ProductBody(
    long Id,
    string Sku,
    string Name,
    string? Description,
    decimal UnitPrice,
    int StockQuantity,
    bool IsActive,
    DateTime CreatedAt,
    DateTime? UpdatedAt);

internal sealed record CustomerBody(
    long Id,
    string Name,
    string Email,
    bool IsActive,
    string? ZipCode,
    string? Street,
    string? Number,
    string? City,
    string? State,
    DateTime CreatedAt,
    DateTime? UpdatedAt);

internal sealed record OrderItemBody(long ProductId, int Quantity, decimal UnitPrice);

internal sealed record OrderBody(
    long Id,
    long CustomerId,
    string Status,
    decimal TotalAmount,
    DateTime CreatedAt,
    DateTime? ConfirmedAt,
    DateTime? CanceledAt,
    IReadOnlyList<OrderItemBody> Items);

internal sealed record OrderSummaryBody(
    long Id,
    long CustomerId,
    string Status,
    decimal TotalAmount,
    DateTime CreatedAt,
    DateTime? ConfirmedAt,
    DateTime? CanceledAt);

internal sealed record MovementBody(
    long Id,
    long ProductId,
    long? OrderId,
    string Type,
    int Quantity,
    string? Reason,
    DateTime CreatedAt);

internal sealed record AddressBody(string ZipCode, string? Street, string? Neighborhood, string City, string State);

internal sealed record ListBody<T>(IReadOnlyList<T> Items, int Page, int PageSize, int TotalItems, int TotalPages);
