using Domain.Users;

namespace Api.Dtos;

public sealed record UserDto(
    Guid Id,
    string Email,
    string DisplayName,
    UserRole Role,
    DateTime CreatedAt)
{
    public static UserDto FromDomainModel(User user)
        => new(
            user.Id.Value,
            user.Email,
            user.DisplayName,
            user.Role,
            user.CreatedAt);
}

public sealed record CreateUserDto(
    string Email,
    string Password,
    string DisplayName);
