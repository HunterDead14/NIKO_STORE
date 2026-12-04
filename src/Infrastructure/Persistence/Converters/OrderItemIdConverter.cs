using Domain.Orders;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Infrastructure.Persistence.Converters;

public sealed class OrderItemIdConverter : ValueConverter<OrderItemId, Guid>
{
    public OrderItemIdConverter()
        : base(id => id.Value, value => new OrderItemId(value))
    {
    }
}
