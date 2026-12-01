using Domain.Products;

namespace Tests.Data.ProductReviews;

public static class ProductReviewsTestData
{
    public static ProductReview FirstTestReview(Product product) => ProductReview.New(
        ProductReviewId.New(),
        product.Id,
        "Oleksandr",
        5,
        "Great tone and sustain");

    public static ProductReview SecondTestReview(Product product) => ProductReview.New(
        ProductReviewId.New(),
        product.Id,
        "Mykola",
        4,
        "Solid build but a bit heavy");

    public static ProductReview ThirdTestReview(Product product) => ProductReview.New(
        ProductReviewId.New(),
        product.Id,
        "Ivan",
        3,
        "Fine for the price");
}
