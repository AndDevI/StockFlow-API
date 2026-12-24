namespace StockFlow.Application.Exceptions;

public sealed class NotFoundException : AppException
{
    public NotFoundException(string code, string message)
        : base(code, message)
    {
    }

    public static NotFoundException Product(long id) =>
        new(ApplicationErrorCodes.ProductNotFound, $"Produto {id} não encontrado.");

    public static NotFoundException Customer(long id) =>
        new(ApplicationErrorCodes.CustomerNotFound, $"Cliente {id} não encontrado.");

    public static NotFoundException Order(long id) =>
        new(ApplicationErrorCodes.OrderNotFound, $"Pedido {id} não encontrado.");

    public static NotFoundException StockMovement(long id) =>
        new(ApplicationErrorCodes.StockMovementNotFound, $"Movimento de estoque {id} não encontrado.");

    public static NotFoundException ZipCode() =>
        new(ApplicationErrorCodes.ZipCodeNotFound, "CEP não encontrado.");
}
