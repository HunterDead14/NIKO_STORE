using Domain.Products;
using LanguageExt;

namespace Application.Common.Interfaces.Queries;

public interface IProductReviewQueries
{
    Task<IReadOnlyList<ProductReview>> GetByProductIdAsync(ProductId productId, CancellationToken ct);

    Task<Option<ProductReview>> GetByIdAsync(ProductId productId, ProductReviewId reviewId, CancellationToken ct);
}
