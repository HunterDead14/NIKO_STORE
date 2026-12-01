using Domain.Products;

namespace Application.ProductReviews.Exceptions;

public abstract class ProductReviewException(ProductReviewId productReviewId, string message, Exception? innerException = null)
    : Exception(message, innerException)
{
    public ProductReviewId ProductReviewId { get; } = productReviewId;
}

public class ProductReviewNotFoundException(ProductReviewId productReviewId)
    : ProductReviewException(productReviewId, $"Product review not found: {productReviewId}");

public class ProductReviewOwnerNotFoundException(ProductId productId)
    : ProductReviewException(ProductReviewId.Empty(), $"Product not found: {productId}")
{
    public ProductId ProductId { get; } = productId;
}

public class ProductReviewAlreadyExistsException(ProductReviewId productReviewId, string authorName)
    : ProductReviewException(productReviewId, $"Review by '{authorName}' for this product already exists");

public class ProductReviewUnhandledException(ProductReviewId productReviewId, Exception? innerException = null)
    : ProductReviewException(productReviewId, "Unexpected error occurred while processing the product review", innerException);
