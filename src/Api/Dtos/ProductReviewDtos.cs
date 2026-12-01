using Domain.Products;

namespace Api.Dtos;

public sealed record ProductReviewDto(
    Guid Id,
    Guid ProductId,
    string AuthorName,
    int Rating,
    string Comment,
    DateTime CreatedAt,
    DateTime? UpdatedAt)
{
    public static ProductReviewDto FromDomainModel(ProductReview review)
        => new(
            review.Id.Value,
            review.ProductId.Value,
            review.AuthorName,
            review.Rating,
            review.Comment,
            review.CreatedAt,
            review.UpdatedAt);
}

public sealed record CreateProductReviewDto(
    string AuthorName,
    int Rating,
    string Comment);

public sealed record UpdateProductReviewDto(
    Guid Id,
    int Rating,
    string Comment);
