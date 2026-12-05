using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Api.Dtos;
using Application.Common.Interfaces.Repositories;
using Application.Common.Interfaces.Services;
using Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Tests.Common.Services;
using Xunit;

namespace Tests.Common;

public abstract class BaseIntegrationTest : IClassFixture<IntegrationTestWebFactory>
{
    protected const string AdminEmail = "admin@niko.test";
    protected const string AdminPassword = "Admin12345";
    private const string CustomerPassword = "password123";

    protected readonly IntegrationTestWebFactory Factory;
    protected readonly ApplicationDbContext Context;
    protected readonly HttpClient Client;
    protected readonly InMemoryNotificationService NotificationService;
    protected readonly string StorageRootPath;

    protected static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    protected BaseIntegrationTest(IntegrationTestWebFactory factory)
    {
        Factory = factory;
        var scope = factory.Services.CreateScope();
        Context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

        Client = factory.WithWebHostBuilderMock()
            .CreateClient(new WebApplicationFactoryClientOptions
            {
                AllowAutoRedirect = false
            });

        Client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(TestAuthHandler.SchemeName);

        NotificationService = factory.NotificationService;
        StorageRootPath = factory.StorageRootPath;
    }

    protected HttpClient CreateAnonymousClient()
        => Factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false
        });

    protected async Task<(HttpClient Client, Guid UserId)> CreateCustomerClientAsync(string prefix)
    {
        var client = CreateAnonymousClient();
        var email = $"{prefix}.{Guid.NewGuid():N}@example.com";

        var registerResponse = await client.PostAsJsonAsync(
            "auth/register",
            new CreateUserDto(email, CustomerPassword, "Test Customer"),
            JsonOptions);
        registerResponse.EnsureSuccessStatusCode();

        var user = await registerResponse.Content.ReadFromJsonAsync<UserDto>(JsonOptions);

        await AuthorizeAsync(client, email, CustomerPassword);

        return (client, user!.Id);
    }

    protected async Task<(HttpClient Client, Guid UserId)> CreateAdminClientAsync()
    {
        await SeedAdminAsync(new AdminSeedSettings
        {
            Email = AdminEmail,
            Password = AdminPassword,
            DisplayName = "Test Admin",
        });

        var client = CreateAnonymousClient();
        await AuthorizeAsync(client, AdminEmail, AdminPassword);

        var admin = await client.GetFromJsonAsync<UserDto>("users/me", JsonOptions);

        return (client, admin!.Id);
    }

    protected async Task SeedAdminAsync(AdminSeedSettings settings)
    {
        using var scope = Factory.Services.CreateScope();

        var seeder = new AdminSeeder(
            scope.ServiceProvider.GetRequiredService<IUserRepository>(),
            scope.ServiceProvider.GetRequiredService<IPasswordHasher>(),
            settings,
            NullLogger<AdminSeeder>.Instance);

        await seeder.SeedAsync(CancellationToken.None);
    }

    private static async Task AuthorizeAsync(HttpClient client, string email, string password)
    {
        var loginResponse = await client.PostAsJsonAsync(
            "auth/login",
            new LoginUserDto(email, password),
            JsonOptions);
        loginResponse.EnsureSuccessStatusCode();

        var token = await loginResponse.Content.ReadFromJsonAsync<AuthTokenDto>(JsonOptions);

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token!.Token);
    }
}
