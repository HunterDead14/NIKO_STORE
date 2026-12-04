using Domain.Products;

namespace Domain.Orders;

public class OrderItem
{
    public OrderItemId Id { get; private set; }
    public OrderId OrderId { get; private set; }
    public ProductId? ProductId { get; private set; }

    public string ProductTitle { get; private set; }
    public decimal UnitPrice { get; private set; }
    public int Quantity { get; private set; }

    public Order? Order { get; private set; }

    private OrderItem(
        OrderItemId id,
        OrderId orderId,
        ProductId? productId,
        string productTitle,
        decimal unitPrice,
        int quantity)
    {
        Id = id;
        OrderId = orderId;
        ProductId = productId;
        ProductTitle = productTitle;
        UnitPrice = unitPrice;
        Quantity = quantity;
    }

    public static OrderItem New(
        OrderItemId id,
        OrderId orderId,
        ProductId productId,
        string productTitle,
        decimal unitPrice,
        int quantity)
        => new(id, orderId, productId, productTitle, unitPrice, quantity);
}
