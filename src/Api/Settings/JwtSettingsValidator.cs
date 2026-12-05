using Microsoft.Extensions.Options;

namespace Api.Settings;

public sealed class JwtSettingsValidator : IValidateOptions<JwtSettings>
{
    public ValidateOptionsResult Validate(string? name, JwtSettings options)
    {
        var failures = new List<string>();

        if (string.IsNullOrWhiteSpace(options.Issuer))
        {
            failures.Add("'Jwt:Issuer' is not configured.");
        }

        if (string.IsNullOrWhiteSpace(options.Audience))
        {
            failures.Add("'Jwt:Audience' is not configured.");
        }

        if (string.IsNullOrWhiteSpace(options.Key) || options.Key.Length < 32)
        {
            failures.Add("'Jwt:Key' must be configured and contain at least 32 characters.");
        }

        if (options.ExpiryMinutes <= 0)
        {
            failures.Add("'Jwt:ExpiryMinutes' must be greater than zero.");
        }

        return failures.Count == 0
            ? ValidateOptionsResult.Success
            : ValidateOptionsResult.Fail(failures);
    }
}
