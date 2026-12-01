using Application.Common.Interfaces.Queries;
using Application.ProductReviews.Exceptions;
using Domain.Products;
using LanguageExt;
using Unit = LanguageExt.Unit;

namespace Application.ProductReviews.Commands;

internal static class ProductReviewOwnerCheck
{
    public static async Task<Either<ProductReviewException, Unit>> EnsureReviewedProductExistsAsync(
        this IProductQueries productQueries,
        ProductId productId,
        CancellationToken cancellationToken)
        => await productQueries.ExistsAsync(productId, cancellationToken)
            ? Unit.Default
            : new ProductReviewOwnerNotFoundException(productId);
}
