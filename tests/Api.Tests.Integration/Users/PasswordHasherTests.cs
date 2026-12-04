using FluentAssertions;
using Infrastructure.Services;
using Xunit;

namespace Api.Tests.Integration.Users;

public class PasswordHasherTests
{
    private readonly PasswordHasher _hasher = new();

    [Fact]
    public void ShouldHashAndVerifyPassword()
    {
        // Arrange
        const string password = "password123";

        // Act
        var hash = _hasher.HashPassword(password);

        // Assert
        hash.Should().NotBe(password);
        hash.Should().StartWith("PBKDF2$");
        _hasher.VerifyPassword(password, hash).Should().BeTrue();
    }

    [Fact]
    public void ShouldRejectWrongPasswordAndMalformedHash()
    {
        // Arrange
        var hash = _hasher.HashPassword("password123");

        // Act / Assert
        _hasher.VerifyPassword("another-password", hash).Should().BeFalse();
        _hasher.VerifyPassword("password123", "not-a-hash").Should().BeFalse();
    }
}
