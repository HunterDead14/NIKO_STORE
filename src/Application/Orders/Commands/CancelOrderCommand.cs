using Application.Common.Interfaces.Repositories;
using Application.Orders.Exceptions;
using Domain.Orders;
using LanguageExt;
using MediatR;

namespace Application.Orders.Commands;

public sealed record CancelOrderCommand(Guid OrderId) : IRequest<Either<OrderException, Order>>;

public sealed class CancelOrderCommandHandler(IOrderRepository orderRepository)
    : IRequestHandler<CancelOrderCommand, Either<OrderException, Order>>
{
    public Task<Either<OrderException, Order>> Handle(
        CancelOrderCommand request,
        CancellationToken cancellationToken)
    {
        var orderId = new OrderId(request.OrderId);

        return orderRepository
            .GetByIdAsync(orderId, cancellationToken)
            .MatchAsync(
                Some: order => order.Status == OrderStatus.Cancelled
                    ? Task.FromResult<Either<OrderException, Order>>(new OrderAlreadyCancelledException(order.Id))
                    : CancelEntityAsync(order, cancellationToken),
                None: () => new OrderNotFoundException(orderId));
    }

    private async Task<Either<OrderException, Order>> CancelEntityAsync(
        Order order,
        CancellationToken cancellationToken)
    {
        try
        {
            order.Cancel();

            return await orderRepository.UpdateAsync(order, cancellationToken);
        }
        catch (Exception exception)
        {
            return new OrderUnhandledException(order.Id, exception);
        }
    }
}
