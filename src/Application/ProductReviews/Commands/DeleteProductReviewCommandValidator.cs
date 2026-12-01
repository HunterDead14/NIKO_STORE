using FluentValidation;

namespace Application.ProductReviews.Commands;

public sealed class DeleteProductReviewCommandValidator : AbstractValidator<DeleteProductReviewCommand>
{
    public DeleteProductReviewCommandValidator()
    {
        RuleFor(command => command.ProductId)
            .NotEqual(Guid.Empty);

        RuleFor(command => command.ReviewId)
            .NotEqual(Guid.Empty);
    }
}
