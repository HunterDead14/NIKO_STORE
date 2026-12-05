using Domain.Orders;
using Domain.Users;

namespace Application.Orders.Filters;

public sealed record OrderFilter(OrderStatus? Status, UserId? UserId);
