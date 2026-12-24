using StockFlow.Domain.Entities;
using StockFlow.Domain.Enums;
using StockFlow.UnitTests.Support;

namespace StockFlow.UnitTests.Domain;

public sealed class StockMovementTests
{
    [Theory]
    [InlineData(StockMovementType.ManualIn)]
    [InlineData(StockMovementType.ManualOut)]
    public void ValidateManual_ManualTypeWithinLimits_IsAccepted(StockMovementType type)
    {
        StockMovement.ValidateManual(type, 1, "Ajuste");
        StockMovement.ValidateManual(type, int.MaxValue, $"  {new string('r', 500)}  ");
    }

    [Theory]
    [InlineData(StockMovementType.OrderOut)]
    [InlineData(StockMovementType.OrderReversal)]
    [InlineData((StockMovementType)0)]
    [InlineData((StockMovementType)99)]
    public void ValidateManual_OtherType_IsRejected(StockMovementType type)
    {
        Rejection.Validation("type", () => StockMovement.ValidateManual(type, 1, "Ajuste"));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void ValidateManual_NonPositiveQuantity_IsRejected(int quantity)
    {
        Rejection.Validation(
            "quantity",
            () => StockMovement.ValidateManual(StockMovementType.ManualIn, quantity, "Ajuste"));
    }

    [Fact]
    public void ValidateManual_InvalidReason_IsRejected()
    {
        foreach (var reason in new[] { null, "", "   ", new string('r', 501) })
        {
            Rejection.Validation(
                "reason",
                () => StockMovement.ValidateManual(StockMovementType.ManualIn, 1, reason));
        }
    }
}
