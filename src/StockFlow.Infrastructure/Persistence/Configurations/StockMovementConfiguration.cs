using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using StockFlow.Domain.Entities;

namespace StockFlow.Infrastructure.Persistence.Configurations;

public sealed class StockMovementConfiguration : IEntityTypeConfiguration<StockMovement>
{
    private const string TypeRule =
        "([Type] IN ('ManualIn','ManualOut') AND [OrderId] IS NULL AND [Reason] IS NOT NULL AND LEN([Reason]) > 0) "
        + "OR ([Type] IN ('OrderOut','OrderReversal') AND [OrderId] IS NOT NULL)";

    public void Configure(EntityTypeBuilder<StockMovement> builder)
    {
        builder.ToTable(table =>
        {
            table.HasCheckConstraint("CK_StockMovements_Quantity", "[Quantity] > 0");
            table.HasCheckConstraint("CK_StockMovements_Type", TypeRule);
        });

        builder.Property(movement => movement.Reason).HasMaxLength(StockMovement.ReasonMaxLength);

        builder.HasOne<Product>()
            .WithMany()
            .HasForeignKey(movement => movement.ProductId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Order>()
            .WithMany()
            .HasForeignKey(movement => movement.OrderId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(movement => new { movement.ProductId, movement.CreatedAt });
        builder.HasIndex(movement => new { movement.OrderId, movement.ProductId, movement.Type })
            .IsUnique()
            .HasFilter("[OrderId] IS NOT NULL")
            .HasDatabaseName(DatabaseNames.UniqueOrderMovement);
    }
}
