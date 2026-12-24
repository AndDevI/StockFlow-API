using Microsoft.Extensions.Logging;
using StockFlow.Domain.Enums;

namespace StockFlow.Application.Logging;

internal static partial class ApplicationLog
{
    [LoggerMessage(
        EventId = 1001,
        EventName = "ProductCreated",
        Level = LogLevel.Information,
        Message = "Produto {ProductId} criado")]
    internal static partial void ProductCreated(this ILogger logger, long productId);

    [LoggerMessage(
        EventId = 1002,
        EventName = "ProductUpdated",
        Level = LogLevel.Information,
        Message = "Produto {ProductId} atualizado")]
    internal static partial void ProductUpdated(this ILogger logger, long productId);

    [LoggerMessage(
        EventId = 1003,
        EventName = "ProductStatusChanged",
        Level = LogLevel.Information,
        Message = "Produto {ProductId} com ativo igual a {IsActive}")]
    internal static partial void ProductStatusChanged(this ILogger logger, long productId, bool isActive);

    [LoggerMessage(
        EventId = 1101,
        EventName = "CustomerCreated",
        Level = LogLevel.Information,
        Message = "Cliente {CustomerId} criado")]
    internal static partial void CustomerCreated(this ILogger logger, long customerId);

    [LoggerMessage(
        EventId = 1102,
        EventName = "CustomerUpdated",
        Level = LogLevel.Information,
        Message = "Cliente {CustomerId} atualizado")]
    internal static partial void CustomerUpdated(this ILogger logger, long customerId);

    [LoggerMessage(
        EventId = 1103,
        EventName = "CustomerStatusChanged",
        Level = LogLevel.Information,
        Message = "Cliente {CustomerId} com ativo igual a {IsActive}")]
    internal static partial void CustomerStatusChanged(this ILogger logger, long customerId, bool isActive);

    [LoggerMessage(
        EventId = 1201,
        EventName = "OrderCreated",
        Level = LogLevel.Information,
        Message = "Pedido {OrderId} criado para o cliente {CustomerId} com {ItemCount} itens e total {TotalAmount}")]
    internal static partial void OrderCreated(
        this ILogger logger,
        long orderId,
        long customerId,
        int itemCount,
        decimal totalAmount);

    [LoggerMessage(
        EventId = 1202,
        EventName = "OrderConfirmed",
        Level = LogLevel.Information,
        Message = "Pedido {OrderId} confirmado com {ItemCount} itens e total {TotalAmount}")]
    internal static partial void OrderConfirmed(this ILogger logger, long orderId, int itemCount, decimal totalAmount);

    [LoggerMessage(
        EventId = 1203,
        EventName = "OrderCanceled",
        Level = LogLevel.Information,
        Message = "Pedido {OrderId} cancelado a partir de {PreviousStatus} com {ReversedItemCount} estornos")]
    internal static partial void OrderCanceled(
        this ILogger logger,
        long orderId,
        OrderStatus previousStatus,
        int reversedItemCount);

    [LoggerMessage(
        EventId = 1301,
        EventName = "StockMovementRegistered",
        Level = LogLevel.Information,
        Message = "Movimento {MovementId} do produto {ProductId} tipo {Type} quantidade {Quantity} saldo {StockQuantity}")]
    internal static partial void StockMovementRegistered(
        this ILogger logger,
        long movementId,
        long productId,
        StockMovementType type,
        int quantity,
        int stockQuantity);
}
