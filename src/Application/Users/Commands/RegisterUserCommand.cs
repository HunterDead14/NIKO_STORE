using Application.Common.Interfaces.Repositories;
using Application.Common.Interfaces.Services;
using Application.Users.Exceptions;
using Domain.Users;
using LanguageExt;
using MediatR;

namespace Application.Users.Commands;

public sealed record RegisterUserCommand(
    string Email,
    string Password,
    string DisplayName) : IRequest<Either<UserException, User>>;

public sealed class RegisterUserCommandHandler(
    IUserRepository userRepository,
    IPasswordHasher passwordHasher)
    : IRequestHandler<RegisterUserCommand, Either<UserException, User>>
{
    public Task<Either<UserException, User>> Handle(
        RegisterUserCommand request,
        CancellationToken cancellationToken)
    {
        var email = request.Email.Trim().ToLowerInvariant();

        return userRepository
            .GetByEmailAsync(email, cancellationToken)
            .MatchAsync(
                Some: _ => new UserAlreadyExistsException(email),
                None: () => CreateEntityAsync(request, email, cancellationToken));
    }

    private async Task<Either<UserException, User>> CreateEntityAsync(
        RegisterUserCommand request,
        string email,
        CancellationToken cancellationToken)
    {
        var userId = UserId.New();

        try
        {
            var user = User.New(
                userId,
                email,
                passwordHasher.HashPassword(request.Password),
                request.DisplayName,
                UserRole.Customer);

            return await userRepository.AddAsync(user, cancellationToken);
        }
        catch (Exception exception)
        {
            return new UserUnhandledException(userId, exception);
        }
    }
}
