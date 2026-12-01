namespace Domain.Products;

public class ProductReview
{
    public ProductReviewId Id { get; private set; }
    public ProductId ProductId { get; private set; }

    public string AuthorName { get; private set; }
    public int Rating { get; private set; }
    public string Comment { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public DateTime? UpdatedAt { get; private set; }

    public Product? Product { get; private set; }

    private ProductReview(
        ProductReviewId id,
        ProductId productId,
        string authorName,
        int rating,
        string comment,
        DateTime createdAt)
    {
        Id = id;
        ProductId = productId;
        AuthorName = authorName;
        Rating = rating;
        Comment = comment;
        CreatedAt = createdAt;
    }

    public static ProductReview New(
        ProductReviewId id,
        ProductId productId,
        string authorName,
        int rating,
        string comment)
        => new(id, productId, authorName, rating, comment, DateTime.UtcNow);

    public void UpdateDetails(int rating, string comment)
    {
        Rating = rating;
        Comment = comment;
        UpdatedAt = DateTime.UtcNow;
    }
}
