namespace Domain.Users;

public class User
{
    public UserId Id { get; private set; }
    public string Email { get; private set; }
    public string PasswordHash { get; private set; }
    public string DisplayName { get; private set; }
    public UserRole Role { get; private set; }
    public DateTime CreatedAt { get; private set; }

    private User(
        UserId id,
        string email,
        string passwordHash,
        string displayName,
        UserRole role,
        DateTime createdAt)
    {
        Id = id;
        Email = email;
        PasswordHash = passwordHash;
        DisplayName = displayName;
        Role = role;
        CreatedAt = createdAt;
    }

    public static User New(
        UserId id,
        string email,
        string passwordHash,
        string displayName,
        UserRole role)
        => new(
            id,
            email.Trim().ToLowerInvariant(),
            passwordHash,
            displayName.Trim(),
            role,
            DateTime.UtcNow);

    public void ChangeDisplayName(string displayName)
        => DisplayName = displayName.Trim();

    public void ChangePasswordHash(string passwordHash)
        => PasswordHash = passwordHash;

    public void ChangeRole(UserRole role)
        => Role = role;
}
