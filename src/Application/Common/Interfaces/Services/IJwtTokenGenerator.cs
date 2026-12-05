using Application.Users;
using Domain.Users;

namespace Application.Common.Interfaces.Services;

public interface IJwtTokenGenerator
{
    AuthToken Generate(User user);
}
