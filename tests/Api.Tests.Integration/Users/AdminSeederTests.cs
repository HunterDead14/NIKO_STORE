using System.Net;
using System.Net.Http.Json;
using Api.Dtos;
using Application.Common.Interfaces.Services;
using Domain.Users;
using FluentAssertions;
using Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Tests.Common;
using Xunit;

namespace Api.Tests.Integration.Users;

public class AdminSeederTests(IntegrationTestWebFactory factory) : BaseIntegrationTest(factory), IAsyncLifetime
{
    private static readonly AdminSeedSettings Settings = new()
    {
        Email = "  Seed.Admin@Niko.Test ",
        Password = "Admin12345",
        DisplayName = "Seed Admin",
    };

    [Fact]
    public async Task ShouldCreateAdminOnlyOnce()
    {
        // Act
        await SeedAdminAsync(Settings);
        await SeedAdminAsync(Settings);

        // Assert
        var dbUsers = await Context.Users.AsNoTracking().ToListAsync();
        dbUsers.Should().ContainSingle();
        dbUsers[0].Email.Should().Be("seed.admin@niko.test");
        dbUsers[0].DisplayName.Should().Be(Settings.DisplayName);
        dbUsers[0].Role.Should().Be(UserRole.Admin);
    }

    [Fact]
    public async Task ShouldStoreAdminPasswordAsHash()
    {
        // Act
        await SeedAdminAsync(Settings);

        // Assert
        var dbUser = await Context.Users.AsNoTracking().SingleAsync();
        dbUser.PasswordHash.Should().NotContain(Settings.Password);

        using var scope = Factory.Services.CreateScope();
        var passwordHasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher>();
        passwordHasher.VerifyPassword(Settings.Password, dbUser.PasswordHash).Should().BeTrue();
    }

    [Fact]
    public async Task ShouldSkipSeedingWhenAdminIsNotConfigured()
    {
        // Act
        await SeedAdminAsync(new AdminSeedSettings());

        // Assert
        var dbUsers = await Context.Users.AsNoTracking().ToListAsync();
        dbUsers.Should().BeEmpty();
    }

    [Fact]
    public async Task ShouldLoginAsSeededAdmin()
    {
        // Arrange
        await SeedAdminAsync(Settings);
        using var client = CreateAnonymousClient();

        // Act
        var response = await client.PostAsJsonAsync(
            "auth/login",
            new LoginUserDto(Settings.Email, Settings.Password),
            JsonOptions);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var token = await response.Content.ReadFromJsonAsync<AuthTokenDto>(JsonOptions);
        token.Should().NotBeNull();
        client.DefaultRequestHeaders.Authorization = new("Bearer", token!.Token);

        var me = await client.GetFromJsonAsync<UserDto>("users/me", JsonOptions);
        me.Should().NotBeNull();
        me!.Role.Should().Be(UserRole.Admin);
    }

    public Task InitializeAsync()
        => Task.CompletedTask;

    public async Task DisposeAsync()
    {
        Context.ChangeTracker.Clear();
        Context.Users.RemoveRange(Context.Users);
        await Context.SaveChangesAsync();
        Context.ChangeTracker.Clear();
    }
}
