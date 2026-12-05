using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Api.Dtos;
using Domain.Categories;
using Domain.Products;
using Domain.Users;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Tests.Common;
using Tests.Data.Categories;
using Tests.Data.Products;
using Tests.Data.Users;
using Xunit;

namespace Api.Tests.Integration.Orders;

public class OrderStockTests : BaseIntegrationTest, IAsyncLifetime
{
    private readonly Category _firstTestCategory;
    private readonly Product _firstTestProduct;
    private readonly Product _fourthTestProduct;
    private readonly User _firstTestUser;

    private readonly string _ordersRoute;

    public OrderStockTests(IntegrationTestWebFactory factory) : base(factory)
    {
        _firstTestCategory = CategoriesTestData.FirstTestCategory();
        _firstTestProduct = ProductsTestData.FirstTestProduct(_firstTestCategory);
        _fourthTestProduct = ProductsTestData.FourthTestProduct(_firstTestCategory);
        _firstTestUser = UsersTestData.FirstTestUser();

        _ordersRoute = "orders";
    }

    [Fact]
    public async Task ShouldDecreaseStockWhenOrderIsCreated()
    {
        // Arrange
        var request = OrderRequest((_firstTestProduct, 2));

        // Act
        var response = await Client.PostAsJsonAsync(_ordersRoute, request, JsonOptions);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Created);

        (await StockOfAsync(_firstTestProduct.Id)).Should().Be(_firstTestProduct.StockQuantity - 2);

        var productDto = await Client.GetFromJsonAsync<ProductDetailsDto>($"products/{_firstTestProduct.Id}", JsonOptions);
        productDto!.StockQuantity.Should().Be(_firstTestProduct.StockQuantity - 2);
    }

    [Fact]
    public async Task ShouldNotCreateOrderBecauseStockIsInsufficient()
    {
        // Arrange
        var request = OrderRequest((_firstTestProduct, 1), (_fourthTestProduct, _fourthTestProduct.StockQuantity + 1));

        // Act
        var response = await Client.PostAsJsonAsync(_ordersRoute, request, JsonOptions);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Conflict);

        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>(JsonOptions);
        problem.Should().NotBeNull();

        var productIds = ((JsonElement)problem!.Extensions["insufficientStockProductIds"]!)
            .EnumerateArray()
            .Select(x => x.GetGuid())
            .ToList();
        productIds.Should().Equal(_fourthTestProduct.Id.Value);

        (await StockOfAsync(_firstTestProduct.Id)).Should().Be(_firstTestProduct.StockQuantity);
        (await StockOfAsync(_fourthTestProduct.Id)).Should().Be(_fourthTestProduct.StockQuantity);

        var dbOrders = await Context.Orders.AsNoTracking().ToListAsync();
        dbOrders.Should().BeEmpty();
    }

    [Fact]
    public async Task ShouldRestoreStockWhenOrderIsCancelled()
    {
        // Arrange
        var createResponse = await Client.PostAsJsonAsync(_ordersRoute, OrderRequest((_firstTestProduct, 2)), JsonOptions);
        var order = await createResponse.Content.ReadFromJsonAsync<OrderDto>(JsonOptions);

        // Act
        var response = await Client.PostAsync($"{_ordersRoute}/{order!.Id}/cancel", content: null);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        (await StockOfAsync(_firstTestProduct.Id)).Should().Be(_firstTestProduct.StockQuantity);
    }

    [Fact]
    public async Task ShouldNotRestoreStockTwiceWhenOrderIsAlreadyCancelled()
    {
        // Arrange
        var createResponse = await Client.PostAsJsonAsync(_ordersRoute, OrderRequest((_firstTestProduct, 2)), JsonOptions);
        var order = await createResponse.Content.ReadFromJsonAsync<OrderDto>(JsonOptions);
        await Client.PostAsync($"{_ordersRoute}/{order!.Id}/cancel", content: null);

        // Act
        var response = await Client.PostAsync($"{_ordersRoute}/{order.Id}/cancel", content: null);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Conflict);

        (await StockOfAsync(_firstTestProduct.Id)).Should().Be(_firstTestProduct.StockQuantity);
    }

    [Fact]
    public async Task ShouldSellLastItemOnlyOnceUnderConcurrentOrders()
    {
        // Arrange
        await Context.Products
            .Where(x => x.Id == _fourthTestProduct.Id)
            .ExecuteUpdateAsync(setters => setters.SetProperty(x => x.StockQuantity, 1));

        var request = OrderRequest((_fourthTestProduct, 1));

        // Act
        var responses = await Task.WhenAll(Enumerable.Range(0, 5)
            .Select(_ => Client.PostAsJsonAsync(_ordersRoute, request, JsonOptions)));

        // Assert
        responses.Count(x => x.StatusCode == HttpStatusCode.Created).Should().Be(1);
        responses.Count(x => x.StatusCode == HttpStatusCode.Conflict).Should().Be(4);

        (await StockOfAsync(_fourthTestProduct.Id)).Should().Be(0);

        var dbOrders = await Context.Orders.AsNoTracking().ToListAsync();
        dbOrders.Should().ContainSingle();
    }

    private CreateOrderDto OrderRequest(params (Product Product, int Quantity)[] lines)
        => new(
            _firstTestUser.Id.Value,
            lines.Select(line => new CreateOrderItemDto(line.Product.Id.Value, line.Quantity)).ToList());

    private Task<int> StockOfAsync(ProductId productId)
        => Context.Products.AsNoTracking()
            .Where(x => x.Id == productId)
            .Select(x => x.StockQuantity)
            .SingleAsync();

    public async Task InitializeAsync()
    {
        await Context.Categories.AddAsync(_firstTestCategory);
        await Context.Products.AddRangeAsync(_firstTestProduct, _fourthTestProduct);
        await Context.Users.AddAsync(_firstTestUser);
        await Context.SaveChangesAsync();
        Context.ChangeTracker.Clear();
    }

    public async Task DisposeAsync()
    {
        Context.ChangeTracker.Clear();
        Context.Orders.RemoveRange(Context.Orders);
        await Context.SaveChangesAsync();
        Context.Products.RemoveRange(Context.Products);
        await Context.SaveChangesAsync();
        Context.Categories.RemoveRange(Context.Categories);
        Context.Users.RemoveRange(Context.Users);
        await Context.SaveChangesAsync();
        Context.ChangeTracker.Clear();
    }
}
