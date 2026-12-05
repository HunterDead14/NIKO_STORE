using Application.Common.Interfaces.Queries;
using Application.Common.Interfaces.Repositories;
using Application.Orders.Filters;
using Domain.Orders;
using Domain.Users;
using LanguageExt;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure.Persistence.Repositories;

public class OrderRepository(ApplicationDbContext context) : IOrderRepository, IOrderQueries
{
    public async Task<Option<Order>> GetByIdAsync(OrderId id, CancellationToken ct)
        => await context.Orders
            .Include(order => order.Items)
            .SingleOrDefaultAsync(order => order.Id == id, ct);

    async Task<Option<Order>> IOrderQueries.GetByIdAsync(OrderId id, CancellationToken ct)
        => await context.Orders
            .AsNoTracking()
            .Include(order => order.Items)
            .SingleOrDefaultAsync(order => order.Id == id, ct);

    public async Task<IReadOnlyList<Order>> GetByUserIdAsync(UserId userId, CancellationToken ct)
        => await context.Orders
            .AsNoTracking()
            .Include(order => order.Items)
            .Where(order => order.UserId == userId)
            .OrderByDescending(order => order.CreatedAt)
            .ToListAsync(ct);

    public async Task<IReadOnlyList<Order>> GetAllAsync(OrderFilter filter, CancellationToken ct)
    {
        var query = context.Orders
            .AsNoTracking()
            .Include(order => order.Items)
            .AsQueryable();

        if (filter.Status is { } status)
        {
            query = query.Where(order => order.Status == status);
        }

        if (filter.UserId is { } userId)
        {
            query = query.Where(order => order.UserId == userId);
        }

        return await query
            .OrderByDescending(order => order.CreatedAt)
            .ToListAsync(ct);
    }

    public async Task<Order> AddAsync(Order order, CancellationToken ct)
    {
        await context.Orders.AddAsync(order, ct);
        await context.SaveChangesAsync(ct);

        return order;
    }

    public async Task<Order> UpdateAsync(Order order, CancellationToken ct)
    {
        await context.SaveChangesAsync(ct);

        return order;
    }
}
