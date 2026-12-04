using FluentValidation;

namespace Application.Orders.Commands;

public sealed class CreateOrderCommandValidator : AbstractValidator<CreateOrderCommand>
{
    public CreateOrderCommandValidator()
    {
        RuleFor(command => command.UserId)
            .NotEqual(Guid.Empty);

        RuleFor(command => command.Items)
            .Cascade(CascadeMode.Stop)
            .NotEmpty()
            .Must(items => items.All(item => item is not null))
            .WithMessage("Order items must not contain empty entries.")
            .Must(items => items.Select(item => item.ProductId).Distinct().Count() == items.Count)
            .WithMessage("Each product can appear in the order only once.");

        RuleForEach(command => command.Items)
            .ChildRules(item =>
            {
                item.RuleFor(line => line.ProductId)
                    .NotEqual(Guid.Empty);

                item.RuleFor(line => line.Quantity)
                    .InclusiveBetween(1, 100);
            });
    }
}
