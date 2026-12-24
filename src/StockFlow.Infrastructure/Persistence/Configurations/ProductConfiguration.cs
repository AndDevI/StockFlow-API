using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using StockFlow.Domain.Entities;

namespace StockFlow.Infrastructure.Persistence.Configurations;

public sealed class ProductConfiguration : IEntityTypeConfiguration<Product>
{
    public void Configure(EntityTypeBuilder<Product> builder)
    {
        builder.ToTable(table =>
        {
            table.HasCheckConstraint("CK_Products_UnitPrice", "[UnitPrice] > 0");
            table.HasCheckConstraint("CK_Products_StockQuantity", "[StockQuantity] >= 0");
        });

        builder.Property(product => product.Sku).HasMaxLength(ProductDetails.SkuMaxLength);
        builder.Property(product => product.Name).HasMaxLength(ProductDetails.NameMaxLength);
        builder.Property(product => product.Description).HasMaxLength(ProductDetails.DescriptionMaxLength);
        builder.Property<byte[]>(DatabaseNames.RowVersion).IsRowVersion().IsRequired();

        builder.HasIndex(product => product.Sku).IsUnique().HasDatabaseName(DatabaseNames.UniqueProductSku);
    }
}
