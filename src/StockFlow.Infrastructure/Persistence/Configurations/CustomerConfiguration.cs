using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using StockFlow.Domain.Entities;
using StockFlow.Domain.Validation;

namespace StockFlow.Infrastructure.Persistence.Configurations;

public sealed class CustomerConfiguration : IEntityTypeConfiguration<Customer>
{
    public void Configure(EntityTypeBuilder<Customer> builder)
    {
        builder.Property(customer => customer.Name).HasMaxLength(CustomerDetails.NameMaxLength);
        builder.Property(customer => customer.Email).HasMaxLength(CustomerDetails.EmailMaxLength);
        builder.Property(customer => customer.ZipCode).HasMaxLength(ZipCodeRules.Length).IsUnicode(false);
        builder.Property(customer => customer.Street).HasMaxLength(CustomerDetails.StreetMaxLength);
        builder.Property(customer => customer.Number).HasMaxLength(CustomerDetails.NumberMaxLength);
        builder.Property(customer => customer.City).HasMaxLength(CustomerDetails.CityMaxLength);
        builder.Property(customer => customer.State).HasMaxLength(CustomerDetails.StateLength).IsUnicode(false);

        builder.HasIndex(customer => customer.Email).IsUnique().HasDatabaseName(DatabaseNames.UniqueCustomerEmail);
    }
}
