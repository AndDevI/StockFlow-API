namespace StockFlow.IntegrationTests.Support;

internal sealed record OrderRow(string Status, decimal TotalAmount, DateTime? ConfirmedAt, DateTime? CanceledAt);

internal sealed record MovementRow(long ProductId, string Type, int Quantity, string? Reason);
