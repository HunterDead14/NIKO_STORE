using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Api.Dtos;
using Domain.Categories;
using Domain.Orders;
using Domain.Products;
using Domain.Users;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Tests.Common;
using Tests.Data.Categories;
using Tests.Data.Orders;
using Tests.Data.Products;
using Tests.Data.Users;
using Xunit;

namespace Api.Tests.Integration.Orders;

public class OrdersControllerTests : BaseIntegrationTest, IAsyncLifetime
{
    private readonly Category _firstTestCategory;
    private readonly Product _firstTestProduct;
    private readonly Product _secondTestProduct;
    private readonly User _firstTestUser;
    private readonly User _secondTestUser;

    private Order _firstTestOrder = null!;
    private Order _secondTestOrder = null!;
    private Order _thirdTestOrder = null!;

    private readonly string _ordersRoute;

    public OrdersControllerTests(IntegrationTestWebFactory factory) : base(factory)
    {
        _firstTestCategory = CategoriesTestData.FirstTestCategory();
        _firstTestProduct = ProductsTestData.FirstTestProduct(_firstTestCategory);
        _secondTestProduct = ProductsTestData.SecondTestProduct(_firstTestCategory);
        _firstTestUser = UsersTestData.FirstTestUser();
        _secondTestUser = UsersTestData.SecondTestUser();

        _ordersRoute = "orders";
    }

    [Fact]
    public async Task ShouldCreateOrder()
    {
        // Arrange
        var request = new CreateOrderDto(
            _secondTestUser.Id.Value,
            [
                new CreateOrderItemDto(_firstTestProduct.Id.Value, 2),
                new CreateOrderItemDto(_secondTestProduct.Id.Value, 1),
            ]);

        // Act
        var response = await Client.PostAsJsonAsync(_ordersRoute, request, JsonOptions);

        // Assert
        response.IsSuccessStatusCode.Should().BeTrue();
        response.StatusCode.Should().Be(HttpStatusCode.Created);
        response.Headers.Location.Should().NotBeNull();

        var responseDto = await response.Content.ReadFromJsonAsync<OrderDto>(JsonOptions);
        responseDto.Should().NotBeNull();
        responseDto!.UserId.Should().Be(_secondTestUser.Id.Value);
        responseDto.Status.Should().Be(OrderStatus.Created);
        responseDto.TotalPrice.Should().Be(_firstTestProduct.Price * 2 + _secondTestProduct.Price);
        responseDto.Items.Should().HaveCount(2);
        responseDto.Items.Should().ContainSingle(x => x.ProductId == _firstTestProduct.Id.Value)
            .Which.Should().BeEquivalentTo(new
            {
                ProductTitle = _firstTestProduct.Title,
                UnitPrice = _firstTestProduct.Price,
                Quantity = 2,
                LineTotal = _firstTestProduct.Price * 2,
            });
        response.Headers.Location!.ToString().Should().Contain(responseDto.Id.ToString());

        var dbOrder = await Context.Orders.AsNoTracking()
            .Include(x => x.Items)
            .FirstOrDefaultAsync(x => x.Id == new OrderId(responseDto.Id));
        dbOrder.Should().NotBeNull();
        dbOrder!.UserId.Should().Be(_secondTestUser.Id);
        dbOrder.Status.Should().Be(OrderStatus.Created);
        dbOrder.Items.Select(x => (x.ProductId, x.Quantity, x.UnitPrice)).Should().BeEquivalentTo(
        [
            (_firstTestProduct.Id, 2, _firstTestProduct.Price),
            (_secondTestProduct.Id, 1, _secondTestProduct.Price),
        ]);
    }

    [Fact]
    public async Task ShouldNotCreateOrderBecauseUserNotFound()
    {
        // Arrange
        var userId = UserId.New();
        var request = new CreateOrderDto(userId.Value, [new CreateOrderItemDto(_firstTestProduct.Id.Value, 1)]);

        // Act
        var response = await Client.PostAsJsonAsync(_ordersRoute, request, JsonOptions);

        // Assert
        response.IsSuccessStatusCode.Should().BeFalse();
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);

        var dbOrders = await Context.Orders.AsNoTracking()
            .Where(x => x.UserId == userId)
            .ToListAsync();
        dbOrders.Should().BeEmpty();
    }

    [Fact]
    public async Task ShouldNotCreateOrderBecauseProductsNotFound()
    {
        // Arrange
        var missingProductId = ProductId.New();
        var request = new CreateOrderDto(
            _secondTestUser.Id.Value,
            [
                new CreateOrderItemDto(_firstTestProduct.Id.Value, 1),
                new CreateOrderItemDto(missingProductId.Value, 1),
            ]);

        // Act
        var response = await Client.PostAsJsonAsync(_ordersRoute, request, JsonOptions);

        // Assert
        response.IsSuccessStatusCode.Should().BeFalse();
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);

        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>(JsonOptions);
        problem.Should().NotBeNull();

        var missingIds = ((JsonElement)problem!.Extensions["missingProductIds"]!)
            .EnumerateArray()
            .Select(x => x.GetGuid())
            .ToList();
        missingIds.Should().Equal(missingProductId.Value);

        var dbOrders = await Context.Orders.AsNoTracking()
            .Where(x => x.UserId == _secondTestUser.Id)
            .ToListAsync();
        dbOrders.Select(x => x.Id).Should().Equal(_thirdTestOrder.Id);
    }

    [Fact]
    public async Task ShouldNotCreateOrderBecauseItemsAreEmpty()
    {
        // Arrange
        var request = new CreateOrderDto(_secondTestUser.Id.Value, []);

        // Act
        var response = await Client.PostAsJsonAsync(_ordersRoute, request, JsonOptions);

        // Assert
        response.IsSuccessStatusCode.Should().BeFalse();
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        var problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>(JsonOptions);
        problem.Should().NotBeNull();
        problem!.Errors.Should().ContainKey("Items");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(101)]
    public async Task ShouldNotCreateOrderBecauseQuantityIsOutOfRange(int quantity)
    {
        // Arrange
        var request = new CreateOrderDto(
            _secondTestUser.Id.Value,
            [new CreateOrderItemDto(_firstTestProduct.Id.Value, quantity)]);

        // Act
        var response = await Client.PostAsJsonAsync(_ordersRoute, request, JsonOptions);

        // Assert
        response.IsSuccessStatusCode.Should().BeFalse();
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        var problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>(JsonOptions);
        problem.Should().NotBeNull();
        problem!.Errors.Should().ContainKey("Items[0].Quantity");
    }

    [Fact]
    public async Task ShouldNotCreateOrderBecauseProductIsDuplicated()
    {
        // Arrange
        var request = new CreateOrderDto(
            _secondTestUser.Id.Value,
            [
                new CreateOrderItemDto(_firstTestProduct.Id.Value, 1),
                new CreateOrderItemDto(_firstTestProduct.Id.Value, 2),
            ]);

        // Act
        var response = await Client.PostAsJsonAsync(_ordersRoute, request, JsonOptions);

        // Assert
        response.IsSuccessStatusCode.Should().BeFalse();
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        var problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>(JsonOptions);
        problem.Should().NotBeNull();
        problem!.Errors.Should().ContainKey("Items");
    }

    [Fact]
    public async Task ShouldGetOrderById()
    {
        // Act
        var response = await Client.GetAsync($"{_ordersRoute}/{_secondTestOrder.Id}");

        // Assert
        response.IsSuccessStatusCode.Should().BeTrue();

        var responseDto = await response.Content.ReadFromJsonAsync<OrderDto>(JsonOptions);
        responseDto.Should().NotBeNull();
        responseDto!.Id.Should().Be(_secondTestOrder.Id.Value);
        responseDto.UserId.Should().Be(_firstTestUser.Id.Value);
        responseDto.Status.Should().Be(OrderStatus.Created);
        responseDto.TotalPrice.Should().Be(_firstTestProduct.Price * 2 + _secondTestProduct.Price);
        responseDto.Items.Select(x => x.ProductTitle).Should()
            .BeEquivalentTo([_firstTestProduct.Title, _secondTestProduct.Title]);
    }

    [Fact]
    public async Task ShouldNotGetOrderBecauseOrderNotFound()
    {
        // Act
        var response = await Client.GetAsync($"{_ordersRoute}/{OrderId.New()}");

        // Assert
        response.IsSuccessStatusCode.Should().BeFalse();
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task ShouldGetOrdersOfUserNewestFirst()
    {
        // Act
        var response = await Client.GetAsync($"users/{_firstTestUser.Id}/orders");

        // Assert
        response.IsSuccessStatusCode.Should().BeTrue();

        var responseDtos = await response.Content.ReadFromJsonAsync<List<OrderDto>>(JsonOptions);
        responseDtos.Should().NotBeNull();
        responseDtos!.Select(x => x.Id).Should()
            .Equal(_secondTestOrder.Id.Value, _firstTestOrder.Id.Value);
    }

    [Fact]
    public async Task ShouldNotGetOrdersBecauseUserNotFound()
    {
        // Act
        var response = await Client.GetAsync($"users/{UserId.New()}/orders");

        // Assert
        response.IsSuccessStatusCode.Should().BeFalse();
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task ShouldCancelOrder()
    {
        // Act
        var response = await Client.PostAsync($"{_ordersRoute}/{_firstTestOrder.Id}/cancel", content: null);

        // Assert
        response.IsSuccessStatusCode.Should().BeTrue();
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var responseDto = await response.Content.ReadFromJsonAsync<OrderDto>(JsonOptions);
        responseDto.Should().NotBeNull();
        responseDto!.Status.Should().Be(OrderStatus.Cancelled);
        responseDto.UpdatedAt.Should().NotBeNull();

        var dbOrder = await Context.Orders.AsNoTracking()
            .FirstAsync(x => x.Id == _firstTestOrder.Id);
        dbOrder.Status.Should().Be(OrderStatus.Cancelled);
        dbOrder.UpdatedAt.Should().NotBeNull();
    }

    [Fact]
    public async Task ShouldNotCancelOrderBecauseOrderIsAlreadyCancelled()
    {
        // Act
        var response = await Client.PostAsync($"{_ordersRoute}/{_thirdTestOrder.Id}/cancel", content: null);

        // Assert
        response.IsSuccessStatusCode.Should().BeFalse();
        response.StatusCode.Should().Be(HttpStatusCode.Conflict);

        var dbOrder = await Context.Orders.AsNoTracking()
            .FirstAsync(x => x.Id == _thirdTestOrder.Id);
        dbOrder.Status.Should().Be(OrderStatus.Cancelled);
    }

    [Fact]
    public async Task ShouldNotCancelOrderBecauseOrderNotFound()
    {
        // Act
        var response = await Client.PostAsync($"{_ordersRoute}/{OrderId.New()}/cancel", content: null);

        // Assert
        response.IsSuccessStatusCode.Should().BeFalse();
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task ShouldKeepOrderPriceWhenProductPriceChanges()
    {
        // Arrange
        var request = new UpdateProductDto(
            _firstTestProduct.Id.Value,
            _firstTestProduct.Title,
            _firstTestProduct.Description,
            _firstTestProduct.Price + 500,
            _firstTestProduct.StockQuantity,
            [_firstTestCategory.Id.Value],
            null);

        // Act
        var updateResponse = await Client.PutAsJsonAsync("products", request, JsonOptions);
        var response = await Client.GetAsync($"{_ordersRoute}/{_firstTestOrder.Id}");

        // Assert
        updateResponse.IsSuccessStatusCode.Should().BeTrue();

        var responseDto = await response.Content.ReadFromJsonAsync<OrderDto>(JsonOptions);
        responseDto.Should().NotBeNull();
        responseDto!.Items.Should().ContainSingle()
            .Which.UnitPrice.Should().Be(_firstTestProduct.Price);
        responseDto.TotalPrice.Should().Be(_firstTestProduct.Price);
    }

    [Fact]
    public async Task ShouldKeepOrderItemsWhenProductIsDeleted()
    {
        // Act
        var deleteResponse = await Client.DeleteAsync($"products/{_firstTestProduct.Id}");
        var response = await Client.GetAsync($"{_ordersRoute}/{_firstTestOrder.Id}");

        // Assert
        deleteResponse.StatusCode.Should().Be(HttpStatusCode.NoContent);

        var responseDto = await response.Content.ReadFromJsonAsync<OrderDto>(JsonOptions);
        responseDto.Should().NotBeNull();
        responseDto!.Items.Should().ContainSingle()
            .Which.Should().BeEquivalentTo(new
            {
                ProductId = (Guid?)null,
                ProductTitle = _firstTestProduct.Title,
                UnitPrice = _firstTestProduct.Price,
            });
    }

    public async Task InitializeAsync()
    {
        await Context.Categories.AddAsync(_firstTestCategory);
        await Context.Products.AddRangeAsync(_firstTestProduct, _secondTestProduct);
        await Context.Users.AddRangeAsync(_firstTestUser, _secondTestUser);

        _firstTestOrder = OrdersTestData.FirstTestOrder(_firstTestUser, _firstTestProduct);
        await Task.Delay(10);
        _secondTestOrder = OrdersTestData.SecondTestOrder(_firstTestUser, _firstTestProduct, _secondTestProduct);
        _thirdTestOrder = OrdersTestData.FirstTestOrder(_secondTestUser, _secondTestProduct);
        _thirdTestOrder.Cancel();

        await Context.Orders.AddRangeAsync(_firstTestOrder, _secondTestOrder, _thirdTestOrder);
        await Context.SaveChangesAsync();
        Context.ChangeTracker.Clear();
    }

    public async Task DisposeAsync()
    {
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
