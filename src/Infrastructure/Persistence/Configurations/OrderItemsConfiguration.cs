using Domain.Orders;
using Domain.Products;
using Infrastructure.Persistence.Converters;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Infrastructure.Persistence.Configurations;

public sealed class OrderItemsConfiguration : IEntityTypeConfiguration<OrderItem>
{
    public void Configure(EntityTypeBuilder<OrderItem> builder)
    {
        builder.ToTable("order_items", table =>
            table.HasCheckConstraint("ck_order_items_quantity", "quantity BETWEEN 1 AND 100"));

        builder.HasKey(item => item.Id);

        builder.Property(item => item.Id)
            .HasConversion(new OrderItemIdConverter());

        builder.Property(item => item.OrderId)
            .HasConversion(new OrderIdConverter());

        builder.Property(item => item.ProductId)
            .HasConversion<ProductIdConverter>();

        builder.Property(item => item.ProductTitle)
            .HasMaxLength(255)
            .IsRequired();

        builder.Property(item => item.UnitPrice)
            .HasPrecision(10, 2)
            .IsRequired();

        builder.Property(item => item.Quantity)
            .IsRequired();

        builder.HasOne(item => item.Order)
            .WithMany(order => order.Items)
            .HasForeignKey(item => item.OrderId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne<Product>()
            .WithMany()
            .HasForeignKey(item => item.ProductId)
            .OnDelete(DeleteBehavior.SetNull);
    }
}
