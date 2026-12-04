using Domain.Users;

namespace Application.Users.Exceptions;

public abstract class UserException(UserId userId, string message, Exception? innerException = null)
    : Exception(message, innerException)
{
    public UserId UserId { get; } = userId;
}

public class UserAlreadyExistsException(string email)
    : UserException(UserId.Empty(), $"User with email '{email}' already exists");

public class UserNotFoundException(UserId userId)
    : UserException(userId, $"User not found: {userId}");

public class InvalidCredentialsException()
    : UserException(UserId.Empty(), "Invalid email or password");

public class UserUnhandledException(UserId userId, Exception? innerException = null)
    : UserException(userId, "Unexpected error occurred while processing the user", innerException);
