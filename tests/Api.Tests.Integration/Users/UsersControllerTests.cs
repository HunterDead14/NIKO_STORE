using System.Net;
using System.Net.Http.Json;
using Api.Dtos;
using Domain.Users;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Tests.Common;
using Tests.Data.Users;
using Xunit;

namespace Api.Tests.Integration.Users;

public class UsersControllerTests : BaseIntegrationTest, IAsyncLifetime
{
    private readonly User _firstTestUser;

    private readonly string _usersRoute;

    public UsersControllerTests(IntegrationTestWebFactory factory) : base(factory)
    {
        _firstTestUser = UsersTestData.FirstTestUser();

        _usersRoute = "users";
    }

    [Fact]
    public async Task ShouldCreateUser()
    {
        // Arrange
        var request = new CreateUserDto("  New.Buyer@Example.com ", "guitar-lover-42", "New Buyer");

        // Act
        var response = await Client.PostAsJsonAsync(_usersRoute, request, JsonOptions);

        // Assert
        response.IsSuccessStatusCode.Should().BeTrue();
        response.StatusCode.Should().Be(HttpStatusCode.Created);
        response.Headers.Location.Should().NotBeNull();

        var body = await response.Content.ReadAsStringAsync();
        body.Should().NotContainEquivalentOf("password");

        var responseDto = await response.Content.ReadFromJsonAsync<UserDto>(JsonOptions);
        responseDto.Should().NotBeNull();
        responseDto!.Email.Should().Be("new.buyer@example.com");
        responseDto.DisplayName.Should().Be(request.DisplayName);
        responseDto.Role.Should().Be(UserRole.Customer);
        response.Headers.Location!.ToString().Should().Contain(responseDto.Id.ToString());

        var dbUser = await Context.Users.AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == new UserId(responseDto.Id));
        dbUser.Should().NotBeNull();
        dbUser!.Email.Should().Be("new.buyer@example.com");
        dbUser.PasswordHash.Should().NotBeNullOrWhiteSpace();
        dbUser.PasswordHash.Should().NotContain(request.Password);
    }

    [Fact]
    public async Task ShouldNotCreateUserBecauseEmailAlreadyExists()
    {
        // Arrange
        var request = new CreateUserDto(_firstTestUser.Email.ToUpperInvariant(), "guitar-lover-42", "Another Buyer");

        // Act
        var response = await Client.PostAsJsonAsync(_usersRoute, request, JsonOptions);

        // Assert
        response.IsSuccessStatusCode.Should().BeFalse();
        response.StatusCode.Should().Be(HttpStatusCode.Conflict);

        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>(JsonOptions);
        problem.Should().NotBeNull();
        problem!.Title.Should().Contain(_firstTestUser.Email);

        var dbUsers = await Context.Users.AsNoTracking().ToListAsync();
        dbUsers.Should().ContainSingle();
    }

    [Fact]
    public async Task ShouldNotCreateUserBecauseDataIsInvalid()
    {
        // Arrange
        var request = new CreateUserDto("not-an-email", "short", string.Empty);

        // Act
        var response = await Client.PostAsJsonAsync(_usersRoute, request, JsonOptions);

        // Assert
        response.IsSuccessStatusCode.Should().BeFalse();
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        var problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>(JsonOptions);
        problem.Should().NotBeNull();
        problem!.Errors.Should().ContainKeys("Email", "Password", "DisplayName");

        var dbUsers = await Context.Users.AsNoTracking().ToListAsync();
        dbUsers.Should().ContainSingle();
    }

    [Fact]
    public async Task ShouldGetUserById()
    {
        // Act
        var response = await Client.GetAsync($"{_usersRoute}/{_firstTestUser.Id}");

        // Assert
        response.IsSuccessStatusCode.Should().BeTrue();

        var body = await response.Content.ReadAsStringAsync();
        body.Should().NotContainEquivalentOf("password");

        var responseDto = await response.Content.ReadFromJsonAsync<UserDto>(JsonOptions);
        responseDto.Should().NotBeNull();
        responseDto!.Id.Should().Be(_firstTestUser.Id.Value);
        responseDto.Email.Should().Be(_firstTestUser.Email);
        responseDto.DisplayName.Should().Be(_firstTestUser.DisplayName);
        responseDto.Role.Should().Be(UserRole.Customer);
    }

    [Fact]
    public async Task ShouldNotGetUserBecauseUserNotFound()
    {
        // Act
        var response = await Client.GetAsync($"{_usersRoute}/{UserId.New()}");

        // Assert
        response.IsSuccessStatusCode.Should().BeFalse();
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    public async Task InitializeAsync()
    {
        await Context.Users.AddAsync(_firstTestUser);
        await Context.SaveChangesAsync();
        Context.ChangeTracker.Clear();
    }

    public async Task DisposeAsync()
    {
        Context.Users.RemoveRange(Context.Users);
        await Context.SaveChangesAsync();
        Context.ChangeTracker.Clear();
    }
}
