using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Api.Dtos;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Tests.Common;
using Tests.Data.Users;
using Xunit;

namespace Api.Tests.Integration.Users;

public class CustomerAuthTests(IntegrationTestWebFactory factory) : BaseIntegrationTest(factory), IAsyncLifetime
{
    [Fact]
    public async Task ShouldRegisterLoginAndReadCurrentUser()
    {
        // Arrange
        using var client = CreateJwtClient();
        var email = UsersTestData.UniqueEmail("customer");
        const string password = "password123";

        // Act
        var registerResponse = await client.PostAsJsonAsync(
            "/auth/register",
            new CreateUserDto(email, password, "Customer"),
            JsonOptions);

        var loginResponse = await client.PostAsJsonAsync(
            "/auth/login",
            new LoginUserDto(email, password),
            JsonOptions);

        // Assert
        registerResponse.StatusCode.Should().Be(HttpStatusCode.Created);

        loginResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        var token = await loginResponse.Content.ReadFromJsonAsync<AuthTokenDto>(JsonOptions);
        token.Should().NotBeNull();
        token!.Token.Should().NotBeNullOrWhiteSpace();
        token.ExpiresAt.Should().BeAfter(DateTime.UtcNow);

        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", token.Token);

        var meResponse = await client.GetAsync("/users/me");
        meResponse.StatusCode.Should().Be(HttpStatusCode.OK);

        var me = await meResponse.Content.ReadFromJsonAsync<UserDto>(JsonOptions);
        me.Should().NotBeNull();
        me!.Email.Should().Be(email.ToLowerInvariant());
        me.DisplayName.Should().Be("Customer");
    }

    [Fact]
    public async Task ShouldRejectLoginWithWrongPasswordAndUnknownEmail()
    {
        // Arrange
        using var client = CreateJwtClient();
        var email = UsersTestData.UniqueEmail("customer");
        const string password = "password123";

        await client.PostAsJsonAsync(
            "/auth/register",
            new CreateUserDto(email, password, "Customer"),
            JsonOptions);

        // Act
        var wrongPassword = await client.PostAsJsonAsync(
            "/auth/login",
            new LoginUserDto(email, "wrong-password"),
            JsonOptions);

        var unknownEmail = await client.PostAsJsonAsync(
            "/auth/login",
            new LoginUserDto(UsersTestData.UniqueEmail("unknown"), password),
            JsonOptions);

        // Assert
        wrongPassword.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        unknownEmail.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task ShouldRejectCurrentUserWithoutToken()
    {
        // Arrange
        using var client = CreateJwtClient();

        // Act
        var response = await client.GetAsync("/users/me");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    public Task InitializeAsync() => Task.CompletedTask;

    public async Task DisposeAsync()
    {
        Context.ChangeTracker.Clear();
        Context.Users.RemoveRange(Context.Users);
        await Context.SaveChangesAsync();
        Context.ChangeTracker.Clear();
    }

    private HttpClient CreateJwtClient()
        => Factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false
        });
}
