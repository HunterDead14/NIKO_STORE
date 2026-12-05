using Application.Common.Interfaces;
using Application.Common.Interfaces.Repositories;
using Application.Orders.Exceptions;
using Domain.Orders;
using LanguageExt;
using MediatR;

namespace Application.Orders.Commands;

public sealed record CancelOrderCommand(Guid OrderId) : IRequest<Either<OrderException, Order>>;

public sealed class CancelOrderCommandHandler(
    IOrderRepository orderRepository,
    IProductRepository productRepository,
    IUnitOfWork unitOfWork)
    : IRequestHandler<CancelOrderCommand, Either<OrderException, Order>>
{
    public async Task<Either<OrderException, Order>> Handle(
        CancelOrderCommand request,
        CancellationToken cancellationToken)
    {
        var orderId = new OrderId(request.OrderId);

        await using var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken);

        try
        {
            var result = await orderRepository
                .GetByIdAsync(orderId, cancellationToken)
                .MatchAsync(
                    Some: order => order.Status == OrderStatus.Cancelled
                        ? Task.FromResult<Either<OrderException, Order>>(new OrderAlreadyCancelledException(order.Id))
                        : CancelEntityAsync(order, cancellationToken),
                    None: () => new OrderNotFoundException(orderId));

            await result.Match(
                Right: _ => transaction.CommitAsync(cancellationToken),
                Left: _ => transaction.RollbackAsync(cancellationToken));

            return result;
        }
        catch (Exception exception)
        {
            await transaction.RollbackAsync(cancellationToken);
            return new OrderUnhandledException(orderId, exception);
        }
    }

    private async Task<Either<OrderException, Order>> CancelEntityAsync(
        Order order,
        CancellationToken cancellationToken)
    {
        order.Cancel();

        foreach (var item in order.Items.Where(item => item.ProductId is not null))
        {
            await productRepository.ReleaseStockAsync(item.ProductId!, item.Quantity, cancellationToken);
        }

        return await orderRepository.UpdateAsync(order, cancellationToken);
    }
}
