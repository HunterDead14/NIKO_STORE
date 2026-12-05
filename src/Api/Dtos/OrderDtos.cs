using Application.Orders.Commands;
using Domain.Orders;

namespace Api.Dtos;

public sealed record OrderItemDto(
    Guid Id,
    Guid? ProductId,
    string ProductTitle,
    decimal UnitPrice,
    int Quantity,
    decimal LineTotal)
{
    public static OrderItemDto FromDomainModel(OrderItem item)
        => new(
            item.Id.Value,
            item.ProductId?.Value,
            item.ProductTitle,
            item.UnitPrice,
            item.Quantity,
            item.UnitPrice * item.Quantity);
}

public sealed record OrderDto(
    Guid Id,
    Guid UserId,
    OrderStatus Status,
    decimal TotalPrice,
    DateTime CreatedAt,
    DateTime? UpdatedAt,
    IReadOnlyList<OrderItemDto> Items)
{
    public static OrderDto FromDomainModel(Order order)
        => new(
            order.Id.Value,
            order.UserId.Value,
            order.Status,
            order.TotalPrice,
            order.CreatedAt,
            order.UpdatedAt,
            order.Items
                .OrderBy(item => item.ProductTitle)
                .Select(OrderItemDto.FromDomainModel)
                .ToList());
}

public sealed record CreateOrderItemDto(
    Guid ProductId,
    int Quantity)
{
    public OrderLine ToDomainModel()
        => new(ProductId, Quantity);
}

public sealed record CreateOrderDto(
    Guid? UserId,
    IReadOnlyList<CreateOrderItemDto> Items)
{
    public CreateOrderCommand ToCommand(Guid userId)
        => new(userId, Items.Select(item => item?.ToDomainModel()).ToList()!);
}
