using Application.Common.Interfaces.Queries;
using Application.Common.Interfaces.Repositories;
using Application.ProductReviews.Exceptions;
using Domain.Products;
using LanguageExt;
using MediatR;

namespace Application.ProductReviews.Commands;

public sealed record UpdateProductReviewCommand(
    Guid ProductId,
    Guid ReviewId,
    int Rating,
    string Comment) : IRequest<Either<ProductReviewException, ProductReview>>;

public sealed class UpdateProductReviewCommandHandler(
    IProductQueries productQueries,
    IProductReviewRepository productReviewRepository)
    : IRequestHandler<UpdateProductReviewCommand, Either<ProductReviewException, ProductReview>>
{
    public Task<Either<ProductReviewException, ProductReview>> Handle(
        UpdateProductReviewCommand request,
        CancellationToken cancellationToken)
    {
        var productId = new ProductId(request.ProductId);
        var reviewId = new ProductReviewId(request.ReviewId);

        return productQueries
            .EnsureReviewedProductExistsAsync(productId, cancellationToken)
            .BindAsync(_ => productReviewRepository
                .GetByIdAsync(productId, reviewId, cancellationToken)
                .MatchAsync(
                    Some: review => UpdateEntityAsync(review, request, cancellationToken),
                    None: () => new ProductReviewNotFoundException(reviewId)));
    }

    private async Task<Either<ProductReviewException, ProductReview>> UpdateEntityAsync(
        ProductReview review,
        UpdateProductReviewCommand request,
        CancellationToken cancellationToken)
    {
        try
        {
            review.UpdateDetails(request.Rating, request.Comment);

            return await productReviewRepository.UpdateAsync(review, cancellationToken);
        }
        catch (Exception exception)
        {
            return new ProductReviewUnhandledException(review.Id, exception);
        }
    }
}
