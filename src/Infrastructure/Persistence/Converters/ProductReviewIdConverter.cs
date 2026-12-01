using Domain.Products;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Infrastructure.Persistence.Converters;

public sealed class ProductReviewIdConverter : ValueConverter<ProductReviewId, Guid>
{
    public ProductReviewIdConverter()
        : base(id => id.Value, value => new ProductReviewId(value))
    {
    }
}
