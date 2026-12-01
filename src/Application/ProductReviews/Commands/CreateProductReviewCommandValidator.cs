using FluentValidation;

namespace Application.ProductReviews.Commands;

public sealed class CreateProductReviewCommandValidator : AbstractValidator<CreateProductReviewCommand>
{
    public CreateProductReviewCommandValidator()
    {
        RuleFor(command => command.ProductId)
            .NotEqual(Guid.Empty);

        RuleFor(command => command.AuthorName)
            .NotEmpty()
            .Length(2, 100);

        RuleFor(command => command.Rating)
            .InclusiveBetween(1, 5);

        RuleFor(command => command.Comment)
            .NotEmpty()
            .Length(3, 1000);
    }
}
