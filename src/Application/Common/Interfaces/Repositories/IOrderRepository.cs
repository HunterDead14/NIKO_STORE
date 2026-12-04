using Domain.Orders;
using LanguageExt;

namespace Application.Common.Interfaces.Repositories;

public interface IOrderRepository
{
    Task<Option<Order>> GetByIdAsync(OrderId id, CancellationToken ct);

    Task<Order> AddAsync(Order order, CancellationToken ct);
    Task<Order> UpdateAsync(Order order, CancellationToken ct);
}
