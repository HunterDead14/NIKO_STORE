using Application.Common.Interfaces.Repositories;
using Application.Common.Interfaces.Services;
using Application.Users;
using Application.Users.Exceptions;
using Domain.Users;
using LanguageExt;
using MediatR;

namespace Application.Users.Commands;

public sealed record LoginUserCommand(
    string Email,
    string Password) : IRequest<Either<UserException, AuthToken>>;

public sealed class LoginUserCommandHandler(
    IUserRepository userRepository,
    IPasswordHasher passwordHasher,
    IJwtTokenGenerator jwtTokenGenerator)
    : IRequestHandler<LoginUserCommand, Either<UserException, AuthToken>>
{
    public Task<Either<UserException, AuthToken>> Handle(
        LoginUserCommand request,
        CancellationToken cancellationToken)
    {
        var email = request.Email.Trim().ToLowerInvariant();

        return userRepository
            .GetByEmailAsync(email, cancellationToken)
            .MatchAsync(
                Some: user => Task.FromResult(Authenticate(user, request.Password)),
                None: () => Task.FromResult<Either<UserException, AuthToken>>(
                    new InvalidCredentialsException()));
    }

    private Either<UserException, AuthToken> Authenticate(User user, string password)
        => passwordHasher.VerifyPassword(password, user.PasswordHash)
            ? jwtTokenGenerator.Generate(user)
            : new InvalidCredentialsException();
}
