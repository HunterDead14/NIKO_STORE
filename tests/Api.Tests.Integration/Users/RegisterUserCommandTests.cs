using Application.Common.Interfaces.Repositories;
using Application.Common.Interfaces.Services;
using Application.Users.Commands;
using Application.Users.Exceptions;
using Domain.Users;
using FluentAssertions;
using LanguageExt;
using Xunit;
using static LanguageExt.Prelude;

namespace Api.Tests.Integration.Users;

public class RegisterUserCommandTests
{
    [Fact]
    public async Task ShouldRegisterCustomerWithNormalizedEmailAndHashedPassword()
    {
        // Arrange
        var repository = new FakeUserRepository();
        var handler = new RegisterUserCommandHandler(repository, new FakePasswordHasher());
        var command = new RegisterUserCommand("  TEST@Example.com ", "password123", " Test Customer ");

        // Act
        var result = await handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsRight.Should().BeTrue();

        var user = result.Match(
            registered => registered,
            error => throw new InvalidOperationException(error.Message));

        user.Email.Should().Be("test@example.com");
        user.DisplayName.Should().Be("Test Customer");
        user.Role.Should().Be(UserRole.Customer);
        user.PasswordHash.Should().Be("hash:password123");
    }

    [Fact]
    public async Task ShouldRejectDuplicateEmail()
    {
        // Arrange
        var repository = new FakeUserRepository();
        var hasher = new FakePasswordHasher();
        var handler = new RegisterUserCommandHandler(repository, hasher);
        await handler.Handle(
            new RegisterUserCommand("same@example.com", "password123", "First Customer"),
            CancellationToken.None);

        // Act
        var result = await handler.Handle(
            new RegisterUserCommand("SAME@example.com", "password123", "Second Customer"),
            CancellationToken.None);

        // Assert
        result.IsLeft.Should().BeTrue();
        result.IfLeft(error => error.Should().BeOfType<UserAlreadyExistsException>());
    }

    [Fact]
    public void ShouldRejectInvalidRegistrationData()
    {
        // Arrange
        var validator = new RegisterUserCommandValidator();

        // Act
        var result = validator.Validate(
            new RegisterUserCommand("not-an-email", "short", "ab"));

        // Assert
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(error => error.PropertyName == nameof(RegisterUserCommand.Email));
        result.Errors.Should().Contain(error => error.PropertyName == nameof(RegisterUserCommand.Password));
        result.Errors.Should().Contain(error => error.PropertyName == nameof(RegisterUserCommand.DisplayName));
    }

    private sealed class FakeUserRepository : IUserRepository
    {
        private readonly List<User> _users = [];

        public Task<Option<User>> GetByIdAsync(UserId id, CancellationToken ct)
            => Task.FromResult(
                _users.FirstOrDefault(user => user.Id == id) is { } user
                    ? Some(user)
                    : Option<User>.None);

        public Task<Option<User>> GetByEmailAsync(string email, CancellationToken ct)
            => Task.FromResult(
                _users.FirstOrDefault(user => user.Email == email.Trim().ToLowerInvariant()) is { } user
                    ? Some(user)
                    : Option<User>.None);

        public Task<User> AddAsync(User user, CancellationToken ct)
        {
            _users.Add(user);
            return Task.FromResult(user);
        }

        public Task<User> UpdateAsync(User user, CancellationToken ct)
            => Task.FromResult(user);
    }

    private sealed class FakePasswordHasher : IPasswordHasher
    {
        public string HashPassword(string password) => $"hash:{password}";

        public bool VerifyPassword(string password, string passwordHash)
            => passwordHash == $"hash:{password}";
    }
}
