using Application.Common.Interfaces.Queries;
using Application.Common.Interfaces.Repositories;
using Application.Orders.Exceptions;
using Domain.Orders;
using Domain.Products;
using Domain.Users;
using LanguageExt;
using MediatR;

namespace Application.Orders.Commands;

public sealed record OrderLine(Guid ProductId, int Quantity);

public sealed record CreateOrderCommand(
    Guid UserId,
    IReadOnlyList<OrderLine> Items) : IRequest<Either<OrderException, Order>>;

public sealed class CreateOrderCommandHandler(
    IUserQueries userQueries,
    IProductQueries productQueries,
    IOrderRepository orderRepository)
    : IRequestHandler<CreateOrderCommand, Either<OrderException, Order>>
{
    public Task<Either<OrderException, Order>> Handle(
        CreateOrderCommand request,
        CancellationToken cancellationToken)
    {
        var userId = new UserId(request.UserId);

        return userQueries
            .EnsureBuyerExistsAsync(userId, cancellationToken)
            .BindAsync(_ => productQueries.EnsureProductsExistAsync(
                request.Items.Select(item => item.ProductId).ToList(),
                cancellationToken))
            .BindAsync(products => CreateEntityAsync(userId, request.Items, products, cancellationToken));
    }

    private async Task<Either<OrderException, Order>> CreateEntityAsync(
        UserId userId,
        IReadOnlyList<OrderLine> lines,
        IReadOnlyList<Product> products,
        CancellationToken cancellationToken)
    {
        var order = Order.New(OrderId.New(), userId);
        var productsById = products.ToDictionary(product => product.Id);

        foreach (var line in lines)
        {
            order.AddItem(productsById[new ProductId(line.ProductId)], line.Quantity);
        }

        try
        {
            return await orderRepository.AddAsync(order, cancellationToken);
        }
        catch (Exception exception)
        {
            return new OrderUnhandledException(order.Id, exception);
        }
    }
}
