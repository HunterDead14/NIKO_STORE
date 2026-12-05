using System.Net;
using System.Net.Http.Json;
using Api.Dtos;
using Domain.Categories;
using Domain.Orders;
using Domain.Products;
using Domain.Users;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Tests.Common;
using Tests.Data.Categories;
using Tests.Data.Orders;
using Tests.Data.Products;
using Tests.Data.Users;
using Xunit;

namespace Api.Tests.Integration.Orders;

public class AdminOrdersTests : BaseIntegrationTest, IAsyncLifetime
{
    private readonly Category _firstTestCategory;
    private readonly Product _firstTestProduct;
    private readonly Product _secondTestProduct;
    private readonly User _firstTestUser;
    private readonly User _secondTestUser;

    private Order _firstTestOrder = null!;
    private Order _secondTestOrder = null!;
    private Order _thirdTestOrder = null!;

    public AdminOrdersTests(IntegrationTestWebFactory factory) : base(factory)
    {
        _firstTestCategory = CategoriesTestData.FirstTestCategory();
        _firstTestProduct = ProductsTestData.FirstTestProduct(_firstTestCategory);
        _secondTestProduct = ProductsTestData.SecondTestProduct(_firstTestCategory);
        _firstTestUser = UsersTestData.FirstTestUser();
        _secondTestUser = UsersTestData.SecondTestUser();
    }

    [Fact]
    public async Task ShouldGetAllOrdersNewestFirstAsAdmin()
    {
        // Arrange
        var (client, _) = await CreateAdminClientAsync();

        // Act
        var response = await client.GetAsync("orders");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var responseDtos = await response.Content.ReadFromJsonAsync<List<OrderDto>>(JsonOptions);
        responseDtos.Should().NotBeNull();
        responseDtos!.Select(x => x.Id).Should()
            .Equal(_thirdTestOrder.Id.Value, _secondTestOrder.Id.Value, _firstTestOrder.Id.Value);
    }

    [Fact]
    public async Task ShouldFilterOrdersByStatus()
    {
        // Arrange
        var (client, _) = await CreateAdminClientAsync();

        // Act
        var response = await client.GetAsync("orders?status=Cancelled");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var responseDtos = await response.Content.ReadFromJsonAsync<List<OrderDto>>(JsonOptions);
        responseDtos.Should().NotBeNull();
        responseDtos!.Select(x => x.Id).Should().Equal(_thirdTestOrder.Id.Value);
    }

    [Fact]
    public async Task ShouldFilterOrdersByUser()
    {
        // Arrange
        var (client, _) = await CreateAdminClientAsync();

        // Act
        var response = await client.GetAsync($"orders?userId={_firstTestUser.Id}");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var responseDtos = await response.Content.ReadFromJsonAsync<List<OrderDto>>(JsonOptions);
        responseDtos.Should().NotBeNull();
        responseDtos!.Select(x => x.Id).Should().Equal(_secondTestOrder.Id.Value, _firstTestOrder.Id.Value);
    }

    [Fact]
    public async Task ShouldNotGetAllOrdersBecauseStatusIsInvalid()
    {
        // Arrange
        var (client, _) = await CreateAdminClientAsync();

        // Act
        var response = await client.GetAsync("orders?status=Shipped");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task ShouldNotGetAllOrdersAsCustomer()
    {
        // Arrange
        var (client, _) = await CreateCustomerClientAsync("customer");

        // Act
        var response = await client.GetAsync("orders");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task ShouldNotGetAllOrdersWithoutToken()
    {
        // Arrange
        using var client = CreateAnonymousClient();

        // Act
        var response = await client.GetAsync("orders");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task ShouldGetForeignOrderAsAdmin()
    {
        // Arrange
        var (client, _) = await CreateAdminClientAsync();

        // Act
        var response = await client.GetAsync($"orders/{_firstTestOrder.Id}");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var responseDto = await response.Content.ReadFromJsonAsync<OrderDto>(JsonOptions);
        responseDto.Should().NotBeNull();
        responseDto!.UserId.Should().Be(_firstTestUser.Id.Value);
    }

    [Fact]
    public async Task ShouldNotGetForeignOrderAsCustomer()
    {
        // Arrange
        var (client, _) = await CreateCustomerClientAsync("customer");

        // Act
        var response = await client.GetAsync($"orders/{_firstTestOrder.Id}");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task ShouldGetForeignUserOrdersAsAdmin()
    {
        // Arrange
        var (client, _) = await CreateAdminClientAsync();

        // Act
        var response = await client.GetAsync($"users/{_firstTestUser.Id}/orders");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var responseDtos = await response.Content.ReadFromJsonAsync<List<OrderDto>>(JsonOptions);
        responseDtos.Should().NotBeNull();
        responseDtos!.Should().HaveCount(2);
    }

    [Fact]
    public async Task ShouldNotGetForeignUserOrdersAsCustomer()
    {
        // Arrange
        var (client, _) = await CreateCustomerClientAsync("customer");

        // Act
        var response = await client.GetAsync($"users/{_firstTestUser.Id}/orders");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task ShouldNotCancelForeignOrderAsCustomer()
    {
        // Arrange
        var (client, _) = await CreateCustomerClientAsync("customer");

        // Act
        var response = await client.PostAsync($"orders/{_firstTestOrder.Id}/cancel", content: null);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);

        var dbOrder = await Context.Orders.AsNoTracking()
            .FirstAsync(x => x.Id == _firstTestOrder.Id);
        dbOrder.Status.Should().Be(OrderStatus.Created);
    }

    [Fact]
    public async Task ShouldCancelForeignOrderAsAdmin()
    {
        // Arrange
        var (client, _) = await CreateAdminClientAsync();

        // Act
        var response = await client.PostAsync($"orders/{_firstTestOrder.Id}/cancel", content: null);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var dbOrder = await Context.Orders.AsNoTracking()
            .FirstAsync(x => x.Id == _firstTestOrder.Id);
        dbOrder.Status.Should().Be(OrderStatus.Cancelled);
    }

    [Fact]
    public async Task ShouldCreateOrderForAnyUserAsAdmin()
    {
        // Arrange
        var (client, _) = await CreateAdminClientAsync();
        var request = new CreateOrderDto(
            _secondTestUser.Id.Value,
            [new CreateOrderItemDto(_firstTestProduct.Id.Value, 1)]);

        // Act
        var response = await client.PostAsJsonAsync("orders", request, JsonOptions);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Created);

        var responseDto = await response.Content.ReadFromJsonAsync<OrderDto>(JsonOptions);
        responseDto.Should().NotBeNull();
        responseDto!.UserId.Should().Be(_secondTestUser.Id.Value);
    }

    public async Task InitializeAsync()
    {
        await Context.Categories.AddAsync(_firstTestCategory);
        await Context.Products.AddRangeAsync(_firstTestProduct, _secondTestProduct);
        await Context.Users.AddRangeAsync(_firstTestUser, _secondTestUser);

        _firstTestOrder = OrdersTestData.FirstTestOrder(_firstTestUser, _firstTestProduct);
        await Task.Delay(10);
        _secondTestOrder = OrdersTestData.SecondTestOrder(_firstTestUser, _firstTestProduct, _secondTestProduct);
        await Task.Delay(10);
        _thirdTestOrder = OrdersTestData.FirstTestOrder(_secondTestUser, _secondTestProduct);
        _thirdTestOrder.Cancel();

        await Context.Orders.AddRangeAsync(_firstTestOrder, _secondTestOrder, _thirdTestOrder);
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
