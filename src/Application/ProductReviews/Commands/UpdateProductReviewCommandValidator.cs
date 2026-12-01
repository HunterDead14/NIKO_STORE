using FluentValidation;

namespace Application.ProductReviews.Commands;

public sealed class UpdateProductReviewCommandValidator : AbstractValidator<UpdateProductReviewCommand>
{
    public UpdateProductReviewCommandValidator()
    {
        RuleFor(command => command.ProductId)
            .NotEqual(Guid.Empty);

        RuleFor(command => command.ReviewId)
            .NotEqual(Guid.Empty);

        RuleFor(command => command.Rating)
            .InclusiveBetween(1, 5);

        RuleFor(command => command.Comment)
            .NotEmpty()
            .Length(3, 1000);
    }
}
