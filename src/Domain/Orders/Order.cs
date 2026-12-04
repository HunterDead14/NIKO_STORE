using Domain.Products;
using Domain.Users;

namespace Domain.Orders;

public class Order
{
    public OrderId Id { get; private set; }
    public UserId UserId { get; private set; }
    public OrderStatus Status { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public DateTime? UpdatedAt { get; private set; }

    public ICollection<OrderItem> Items { get; private set; } = [];

    public decimal TotalPrice => Items.Sum(item => item.UnitPrice * item.Quantity);

    private Order(OrderId id, UserId userId, OrderStatus status, DateTime createdAt)
    {
        Id = id;
        UserId = userId;
        Status = status;
        CreatedAt = createdAt;
    }

    public static Order New(OrderId id, UserId userId)
        => new(id, userId, OrderStatus.Created, DateTime.UtcNow);

    public void AddItem(Product product, int quantity)
        => Items.Add(OrderItem.New(OrderItemId.New(), Id, product.Id, product.Title, product.Price, quantity));

    public void Cancel()
    {
        Status = OrderStatus.Cancelled;
        UpdatedAt = DateTime.UtcNow;
    }
}
