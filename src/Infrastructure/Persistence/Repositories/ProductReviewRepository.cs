using Application.Common.Interfaces.Queries;
using Application.Common.Interfaces.Repositories;
using Domain.Products;
using LanguageExt;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure.Persistence.Repositories;

public class ProductReviewRepository(ApplicationDbContext context) : IProductReviewRepository, IProductReviewQueries
{
    public async Task<IReadOnlyList<ProductReview>> GetByProductIdAsync(ProductId productId, CancellationToken ct)
        => await context.ProductReviews
            .AsNoTracking()
            .Where(review => review.ProductId == productId)
            .OrderByDescending(review => review.CreatedAt)
            .ToListAsync(ct);

    public async Task<Option<ProductReview>> GetByIdAsync(
        ProductId productId,
        ProductReviewId reviewId,
        CancellationToken ct)
        => await context.ProductReviews
            .SingleOrDefaultAsync(review => review.ProductId == productId && review.Id == reviewId, ct);

    async Task<Option<ProductReview>> IProductReviewQueries.GetByIdAsync(
        ProductId productId,
        ProductReviewId reviewId,
        CancellationToken ct)
        => await context.ProductReviews
            .AsNoTracking()
            .SingleOrDefaultAsync(review => review.ProductId == productId && review.Id == reviewId, ct);

    public async Task<Option<ProductReview>> GetByAuthorAsync(
        ProductId productId,
        string authorName,
        CancellationToken ct)
        => await context.ProductReviews
            .AsNoTracking()
            .SingleOrDefaultAsync(review => review.ProductId == productId && review.AuthorName == authorName, ct);

    public async Task<ProductReview> AddAsync(ProductReview review, CancellationToken ct)
    {
        await context.ProductReviews.AddAsync(review, ct);
        await context.SaveChangesAsync(ct);

        return review;
    }

    public async Task<ProductReview> UpdateAsync(ProductReview review, CancellationToken ct)
    {
        await context.SaveChangesAsync(ct);

        return review;
    }

    public async Task<ProductReview> DeleteAsync(ProductReview review, CancellationToken ct)
    {
        context.ProductReviews.Remove(review);
        await context.SaveChangesAsync(ct);

        return review;
    }
}
