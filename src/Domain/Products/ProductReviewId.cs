namespace Domain.Products;

public record ProductReviewId(Guid Value)
{
    public static ProductReviewId New() => new(Guid.NewGuid());
    public static ProductReviewId Empty() => new(Guid.Empty);
    public override string ToString() => Value.ToString();
}
