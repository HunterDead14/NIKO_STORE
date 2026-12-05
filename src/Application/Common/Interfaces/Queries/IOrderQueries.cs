using Application.Orders.Filters;
using Domain.Orders;
using Domain.Users;
using LanguageExt;

namespace Application.Common.Interfaces.Queries;

public interface IOrderQueries
{
    Task<Option<Order>> GetByIdAsync(OrderId id, CancellationToken ct);

    Task<IReadOnlyList<Order>> GetByUserIdAsync(UserId userId, CancellationToken ct);

    Task<IReadOnlyList<Order>> GetAllAsync(OrderFilter filter, CancellationToken ct);
}
