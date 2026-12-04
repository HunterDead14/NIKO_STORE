using Domain.Users;
using LanguageExt;

namespace Application.Common.Interfaces.Repositories;

public interface IUserRepository
{
    Task<Option<User>> GetByIdAsync(UserId id, CancellationToken ct);

    Task<Option<User>> GetByEmailAsync(string email, CancellationToken ct);

    Task<User> AddAsync(User user, CancellationToken ct);

    Task<User> UpdateAsync(User user, CancellationToken ct);
}
