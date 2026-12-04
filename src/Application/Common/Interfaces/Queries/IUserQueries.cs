using Domain.Users;
using LanguageExt;

namespace Application.Common.Interfaces.Queries;

public interface IUserQueries
{
    Task<Option<User>> GetByIdAsync(UserId id, CancellationToken ct);
}
