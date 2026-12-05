using FluentValidation;

namespace Application.Products.Commands;

public sealed class UpdateProductCommandValidator : AbstractValidator<UpdateProductCommand>
{
    public UpdateProductCommandValidator()
    {
        RuleFor(command => command.ProductId)
            .NotEqual(Guid.Empty);

        RuleFor(command => command.Title)
            .NotEmpty()
            .Length(3, 255);

        RuleFor(command => command.Description)
            .NotEmpty()
            .Length(3, 500);

        RuleFor(command => command.Price)
            .GreaterThan(0)
            .LessThanOrEqualTo(1_000_000)
            .PrecisionScale(10, 2, true);

        RuleFor(command => command.StockQuantity)
            .InclusiveBetween(0, 100_000);

        RuleFor(command => command.CategoryIds)
            .NotEmpty();

        RuleForEach(command => command.CategoryIds)
            .NotEqual(Guid.Empty);
    }
}
