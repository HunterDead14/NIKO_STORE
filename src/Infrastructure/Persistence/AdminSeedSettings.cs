using Microsoft.Extensions.Configuration;

namespace Infrastructure.Persistence;

public sealed class AdminSeedSettings
{
    public const string SectionName = "Admin";
    private const string DefaultDisplayName = "Administrator";

    public string Email { get; init; } = string.Empty;
    public string Password { get; init; } = string.Empty;
    public string DisplayName { get; init; } = DefaultDisplayName;

    public bool IsConfigured
        => !string.IsNullOrWhiteSpace(Email) && !string.IsNullOrWhiteSpace(Password);

    public static AdminSeedSettings FromConfiguration(IConfiguration configuration)
    {
        var section = configuration.GetSection(SectionName);
        var displayName = section["DisplayName"];

        return new AdminSeedSettings
        {
            Email = section["Email"] ?? string.Empty,
            Password = section["Password"] ?? string.Empty,
            DisplayName = string.IsNullOrWhiteSpace(displayName) ? DefaultDisplayName : displayName,
        };
    }
}
