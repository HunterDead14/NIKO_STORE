using Application.Common.Interfaces.Repositories;
using Application.Common.Interfaces.Services;
using Domain.Users;
using Microsoft.Extensions.Logging;

namespace Infrastructure.Persistence;

public sealed class AdminSeeder(
    IUserRepository userRepository,
    IPasswordHasher passwordHasher,
    AdminSeedSettings settings,
    ILogger<AdminSeeder> logger)
{
    public async Task SeedAsync(CancellationToken cancellationToken)
    {
        if (!settings.IsConfigured)
        {
            logger.LogInformation("Admin account is not configured, seeding skipped");
            return;
        }

        var email = settings.Email.Trim().ToLowerInvariant();
        var existing = await userRepository.GetByEmailAsync(email, cancellationToken);

        if (existing.IsSome)
        {
            logger.LogInformation("Admin account {Email} already exists", email);
            return;
        }

        var admin = User.New(
            UserId.New(),
            email,
            passwordHasher.HashPassword(settings.Password),
            settings.DisplayName,
            UserRole.Admin);

        await userRepository.AddAsync(admin, cancellationToken);

        logger.LogInformation("Admin account {Email} created", email);
    }
}
