using Application.Common.Interfaces;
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
    IProductRepository productRepository,
    IOrderRepository orderRepository,
    IUnitOfWork unitOfWork)
    : IRequestHandler<CreateOrderCommand, Either<OrderException, Order>>
{
    public async Task<Either<OrderException, Order>> Handle(
        CreateOrderCommand request,
        CancellationToken cancellationToken)
    {
        var userId = new UserId(request.UserId);

        await using var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken);

        try
        {
            var result = await userQueries
                .EnsureBuyerExistsAsync(userId, cancellationToken)
                .BindAsync(_ => productQueries.EnsureProductsExistAsync(
                    request.Items.Select(item => item.ProductId).ToList(),
                    cancellationToken))
                .BindAsync(products => ReserveStockAsync(request.Items, products, cancellationToken))
                .BindAsync(products => CreateEntityAsync(userId, request.Items, products, cancellationToken));

            await result.Match(
                Right: _ => transaction.CommitAsync(cancellationToken),
                Left: _ => transaction.RollbackAsync(cancellationToken));

            return result;
        }
        catch (Exception exception)
        {
            await transaction.RollbackAsync(cancellationToken);
            return new OrderUnhandledException(OrderId.Empty(), exception);
        }
    }

    private async Task<Either<OrderException, IReadOnlyList<Product>>> ReserveStockAsync(
        IReadOnlyList<OrderLine> lines,
        IReadOnlyList<Product> products,
        CancellationToken cancellationToken)
    {
        var shortages = new List<ProductId>();

        foreach (var line in lines.OrderBy(line => line.ProductId))
        {
            var productId = new ProductId(line.ProductId);
            var reserved = await productRepository.TryReserveStockAsync(productId, line.Quantity, cancellationToken);

            if (!reserved)
            {
                shortages.Add(productId);
            }
        }

        return shortages.Count == 0
            ? Either<OrderException, IReadOnlyList<Product>>.Right(products)
            : new OrderInsufficientStockException(shortages);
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
