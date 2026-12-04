using Domain.Users;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Tests.Common;
using Tests.Data.Users;
using Xunit;

namespace Api.Tests.Integration.Users;

public class UserPersistenceTests(IntegrationTestWebFactory factory) : BaseIntegrationTest(factory), IAsyncLifetime
{
    [Fact]
    public async Task ShouldPersistUserAndFindByEmail()
    {
        // Arrange
        var user = UsersTestData.FirstTestUser();

        // Act
        Context.Users.Add(user);
        await Context.SaveChangesAsync();
        Context.ChangeTracker.Clear();

        var persisted = await Context.Users
            .AsNoTracking()
            .SingleOrDefaultAsync(item => item.Email == user.Email);

        // Assert
        persisted.Should().NotBeNull();
        persisted!.Id.Should().Be(user.Id);
        persisted.Email.Should().Be(user.Email);
        persisted.DisplayName.Should().Be(user.DisplayName);
        persisted.Role.Should().Be(UserRole.Customer);
    }

    [Fact]
    public async Task ShouldRejectDuplicateEmailAtDatabaseLevel()
    {
        // Arrange
        var first = UsersTestData.FirstTestUser();
        var second = User.New(
            UserId.New(),
            first.Email,
            "another-hash",
            "Another Customer",
            UserRole.Customer);

        Context.Users.Add(first);
        await Context.SaveChangesAsync();
        Context.ChangeTracker.Clear();

        // Act
        Context.Users.Add(second);
        var act = async () => await Context.SaveChangesAsync();

        // Assert
        await act.Should().ThrowAsync<DbUpdateException>();
    }

    public Task InitializeAsync() => Task.CompletedTask;

    public async Task DisposeAsync()
    {
        Context.ChangeTracker.Clear();
        Context.Users.RemoveRange(Context.Users);
        await Context.SaveChangesAsync();
        Context.ChangeTracker.Clear();
    }
}
