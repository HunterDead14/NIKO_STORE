using Application.Common.Interfaces.Queries;
using Application.Common.Interfaces.Repositories;
using Domain.Users;
using LanguageExt;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure.Persistence.Repositories;

public class UserRepository(ApplicationDbContext context) : IUserRepository, IUserQueries
{
    public async Task<Option<User>> GetByIdAsync(UserId id, CancellationToken ct)
        => await context.Users
            .SingleOrDefaultAsync(user => user.Id == id, ct);

    async Task<Option<User>> IUserQueries.GetByIdAsync(UserId id, CancellationToken ct)
        => await context.Users
            .AsNoTracking()
            .SingleOrDefaultAsync(user => user.Id == id, ct);

    public async Task<Option<User>> GetByEmailAsync(string email, CancellationToken ct)
        => await context.Users
            .AsNoTracking()
            .SingleOrDefaultAsync(user => user.Email == email, ct);

    public async Task<User> AddAsync(User user, CancellationToken ct)
    {
        await context.Users.AddAsync(user, ct);
        await context.SaveChangesAsync(ct);

        return user;
    }

    public async Task<User> UpdateAsync(User user, CancellationToken ct)
    {
        await context.SaveChangesAsync(ct);

        return user;
    }
}
