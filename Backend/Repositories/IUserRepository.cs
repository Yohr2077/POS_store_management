using Backend.Models;

namespace Backend.Repositories;

public interface IUserRepository
{
    Task<User?> GetByEmailAsync(
        string canonicalEmail,
        CancellationToken cancellationToken = default);

    Task<User?> GetByIdAsync(
        Guid userId,
        CancellationToken cancellationToken = default);

    Task AddAsync(
        User user,
        CancellationToken cancellationToken = default);
}
