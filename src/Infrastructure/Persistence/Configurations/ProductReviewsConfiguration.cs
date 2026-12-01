using Domain.Products;
using Infrastructure.Persistence.Converters;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Infrastructure.Persistence.Configurations;

public sealed class ProductReviewsConfiguration : IEntityTypeConfiguration<ProductReview>
{
    public void Configure(EntityTypeBuilder<ProductReview> builder)
    {
        builder.ToTable("product_reviews", table =>
            table.HasCheckConstraint("ck_product_reviews_rating", "rating BETWEEN 1 AND 5"));

        builder.HasKey(review => review.Id);

        builder.Property(review => review.Id)
            .HasConversion(new ProductReviewIdConverter());

        builder.Property(review => review.ProductId)
            .HasConversion(new ProductIdConverter());

        builder.Property(review => review.AuthorName)
            .HasMaxLength(100)
            .IsRequired();

        builder.Property(review => review.Rating)
            .IsRequired();

        builder.Property(review => review.Comment)
            .HasMaxLength(1000)
            .IsRequired();

        builder.Property(review => review.CreatedAt)
            .HasConversion(new DateTimeUtcConverter())
            .HasDefaultValueSql("timezone('utc', now())");

        builder.Property(review => review.UpdatedAt)
            .HasConversion(new DateTimeUtcConverter());

        builder.HasIndex(review => new { review.ProductId, review.AuthorName })
            .IsUnique();

        builder.HasOne(review => review.Product)
            .WithMany(product => product.Reviews)
            .HasForeignKey(review => review.ProductId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
