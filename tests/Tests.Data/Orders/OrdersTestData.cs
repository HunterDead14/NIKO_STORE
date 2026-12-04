using Domain.Orders;
using Domain.Products;
using Domain.Users;

namespace Tests.Data.Orders;

public static class OrdersTestData
{
    public static Order FirstTestOrder(User user, Product product)
        => Create(user, (product, 1));

    public static Order SecondTestOrder(User user, Product firstProduct, Product secondProduct)
        => Create(user, (firstProduct, 2), (secondProduct, 1));

    private static Order Create(User user, params (Product Product, int Quantity)[] lines)
    {
        var order = Order.New(OrderId.New(), user.Id);

        foreach (var (product, quantity) in lines)
        {
            order.AddItem(product, quantity);
        }

        return order;
    }
}
