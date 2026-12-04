using Domain.Users;

namespace Tests.Data.Users;

public static class UsersTestData
{
    public static User FirstTestUser()
        => User.New(
            UserId.New(),
            UniqueEmail("customer"),
            "hashed-password",
            "Test Customer",
            UserRole.Customer);

    public static User SecondTestUser()
        => User.New(
            UserId.New(),
            UniqueEmail("second"),
            "hashed-password",
            "Second Customer",
            UserRole.Customer);

    public static string UniqueEmail(string prefix)
        => $"{prefix}.{Guid.NewGuid():N}@example.com";
}
