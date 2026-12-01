using Domain.Products;
using LanguageExt;

namespace Application.Common.Interfaces.Repositories;

public interface IProductReviewRepository
{
    Task<Option<ProductReview>> GetByIdAsync(ProductId productId, ProductReviewId reviewId, CancellationToken ct);
    Task<Option<ProductReview>> GetByAuthorAsync(ProductId productId, string authorName, CancellationToken ct);

    Task<ProductReview> AddAsync(ProductReview review, CancellationToken ct);
    Task<ProductReview> UpdateAsync(ProductReview review, CancellationToken ct);
    Task<ProductReview> DeleteAsync(ProductReview review, CancellationToken ct);
}
