using Application.Common.Interfaces.Queries;
using Application.Common.Interfaces.Repositories;
using Application.ProductReviews.Exceptions;
using Domain.Products;
using LanguageExt;
using MediatR;

namespace Application.ProductReviews.Commands;

public sealed record DeleteProductReviewCommand(
    Guid ProductId,
    Guid ReviewId) : IRequest<Either<ProductReviewException, ProductReview>>;

public sealed class DeleteProductReviewCommandHandler(
    IProductQueries productQueries,
    IProductReviewRepository productReviewRepository)
    : IRequestHandler<DeleteProductReviewCommand, Either<ProductReviewException, ProductReview>>
{
    public Task<Either<ProductReviewException, ProductReview>> Handle(
        DeleteProductReviewCommand request,
        CancellationToken cancellationToken)
    {
        var productId = new ProductId(request.ProductId);
        var reviewId = new ProductReviewId(request.ReviewId);

        return productQueries
            .EnsureReviewedProductExistsAsync(productId, cancellationToken)
            .BindAsync(_ => productReviewRepository
                .GetByIdAsync(productId, reviewId, cancellationToken)
                .MatchAsync(
                    Some: review => DeleteEntityAsync(review, cancellationToken),
                    None: () => new ProductReviewNotFoundException(reviewId)));
    }

    private async Task<Either<ProductReviewException, ProductReview>> DeleteEntityAsync(
        ProductReview review,
        CancellationToken cancellationToken)
    {
        try
        {
            return await productReviewRepository.DeleteAsync(review, cancellationToken);
        }
        catch (Exception exception)
        {
            return new ProductReviewUnhandledException(review.Id, exception);
        }
    }
}
