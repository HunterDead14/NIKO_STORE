using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Api.Dtos;
using Domain.Categories;
using Domain.Products;
using Domain.Users;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Tests.Common;
using Tests.Data.Categories;
using Tests.Data.Products;
using Tests.Data.Users;
using Xunit;

namespace Api.Tests.Integration.Users;

public class CustomerOrderTests(IntegrationTestWebFactory factory) : BaseIntegrationTest(factory), IAsyncLifetime
{
    private Category _category = null!;
    private Product _product = null!;

    [Fact]
    public async Task CustomerCanCreateOnlyOwnOrderAndReadIt()
    {
        // Arrange
        using var firstCustomer = CreateJwtClient();
        using var secondCustomer = CreateJwtClient();

        var first = await RegisterAndLoginAsync(firstCustomer, "first-customer");
        var second = await RegisterAndLoginAsync(secondCustomer, "second-customer");

        firstCustomer.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", first.Token);
        secondCustomer.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", second.Token);

        var item = new CreateOrderItemDto(_product.Id.Value, 1);

        // Act
        var foreignOrderResponse = await firstCustomer.PostAsJsonAsync(
            "/orders",
            new CreateOrderDto(second.User.Id, [item]),
            JsonOptions);

        var ownOrderResponse = await firstCustomer.PostAsJsonAsync(
            "/orders",
            new CreateOrderDto(null, [item]),
            JsonOptions);

        // Assert
        foreignOrderResponse.StatusCode.Should().Be(HttpStatusCode.Forbidden);

        ownOrderResponse.StatusCode.Should().Be(HttpStatusCode.Created);
        var order = await ownOrderResponse.Content.ReadFromJsonAsync<OrderDto>(JsonOptions);
        order.Should().NotBeNull();
        order!.UserId.Should().Be(first.User.Id);

        var foreignRead = await secondCustomer.GetAsync($"/orders/{order.Id}");
        foreignRead.StatusCode.Should().Be(HttpStatusCode.Forbidden);

        var ownRead = await firstCustomer.GetAsync($"/orders/{order.Id}");
        ownRead.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    public async Task InitializeAsync()
    {
        _category = CategoriesTestData.FirstTestCategory();
        _product = ProductsTestData.FirstTestProduct(_category);

        await Context.Categories.AddAsync(_category);
        await Context.Products.AddAsync(_product);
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

    private async Task<(UserDto User, string Token)> RegisterAndLoginAsync(
        HttpClient client,
        string prefix)
    {
        var email = UsersTestData.UniqueEmail(prefix);
        const string password = "password123";

        var registerResponse = await client.PostAsJsonAsync(
            "/auth/register",
            new CreateUserDto(email, password, "Customer"),
            JsonOptions);

        registerResponse.StatusCode.Should().Be(HttpStatusCode.Created);
        var user = await registerResponse.Content.ReadFromJsonAsync<UserDto>(JsonOptions);
        user.Should().NotBeNull();

        var loginResponse = await client.PostAsJsonAsync(
            "/auth/login",
            new LoginUserDto(email, password),
            JsonOptions);

        loginResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        var token = await loginResponse.Content.ReadFromJsonAsync<AuthTokenDto>(JsonOptions);
        token.Should().NotBeNull();

        return (user!, token!.Token);
    }

    private HttpClient CreateJwtClient()
        => Factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false
        });
}
