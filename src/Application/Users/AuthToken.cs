namespace Application.Users;

public sealed record AuthToken(string Token, DateTime ExpiresAt);
