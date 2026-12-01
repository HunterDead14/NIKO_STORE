using Application.Common.Interfaces.Queries;
using Application.Common.Interfaces.Repositories;
using Application.ProductReviews.Exceptions;
using Domain.Products;
using LanguageExt;
using MediatR;

namespace Application.ProductReviews.Commands;

public sealed record CreateProductReviewCommand(
    Guid ProductId,
    string AuthorName,
    int Rating,
    string Comment) : IRequest<Either<ProductReviewException, ProductReview>>;

public sealed class CreateProductReviewCommandHandler(
    IProductQueries productQueries,
    IProductReviewRepository productReviewRepository)
    : IRequestHandler<CreateProductReviewCommand, Either<ProductReviewException, ProductReview>>
{
    public Task<Either<ProductReviewException, ProductReview>> Handle(
        CreateProductReviewCommand request,
        CancellationToken cancellationToken)
    {
        var productId = new ProductId(request.ProductId);

        return productQueries
            .EnsureReviewedProductExistsAsync(productId, cancellationToken)
            .BindAsync(_ => productReviewRepository
                .GetByAuthorAsync(productId, request.AuthorName, cancellationToken)
                .MatchAsync(
                    Some: existing => new ProductReviewAlreadyExistsException(existing.Id, request.AuthorName),
                    None: () => CreateEntityAsync(productId, request, cancellationToken)));
    }

    private async Task<Either<ProductReviewException, ProductReview>> CreateEntityAsync(
        ProductId productId,
        CreateProductReviewCommand request,
        CancellationToken cancellationToken)
    {
        var review = ProductReview.New(
            ProductReviewId.New(),
            productId,
            request.AuthorName,
            request.Rating,
            request.Comment);

        try
        {
            return await productReviewRepository.AddAsync(review, cancellationToken);
        }
        catch (Exception exception)
        {
            return new ProductReviewUnhandledException(review.Id, exception);
        }
    }
}
