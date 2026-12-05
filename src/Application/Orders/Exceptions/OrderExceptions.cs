using Domain.Orders;
using Domain.Products;
using Domain.Users;

namespace Application.Orders.Exceptions;

public abstract class OrderException(OrderId orderId, string message, Exception? innerException = null)
    : Exception(message, innerException)
{
    public OrderId OrderId { get; } = orderId;
}

public class OrderNotFoundException(OrderId orderId)
    : OrderException(orderId, $"Order not found: {orderId}");

public class OrderUserNotFoundException(UserId userId)
    : OrderException(OrderId.Empty(), $"User not found: {userId}")
{
    public UserId UserId { get; } = userId;
}

public class OrderProductsNotFoundException(IReadOnlyList<ProductId> missingProductIds)
    : OrderException(OrderId.Empty(), $"Products not found: {string.Join(", ", missingProductIds)}")
{
    public IReadOnlyList<ProductId> MissingProductIds { get; } = missingProductIds;
}

public class OrderInsufficientStockException(IReadOnlyList<ProductId> productIds)
    : OrderException(OrderId.Empty(), $"Not enough stock for products: {string.Join(", ", productIds)}")
{
    public IReadOnlyList<ProductId> ProductIds { get; } = productIds;
}

public class OrderAlreadyCancelledException(OrderId orderId)
    : OrderException(orderId, $"Order is already cancelled: {orderId}");

public class OrderUnhandledException(OrderId orderId, Exception? innerException = null)
    : OrderException(orderId, "Unexpected error occurred while processing the order", innerException);
