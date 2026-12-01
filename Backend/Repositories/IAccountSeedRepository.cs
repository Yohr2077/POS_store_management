using Backend.Models;
using Backend.Seeding;

namespace Backend.Repositories;

public interface IAccountSeedRepository
{
    Task<AccountSeedResult> CreateAsync(
        User user,
        bool createEmployee,
        CancellationToken cancellationToken = default);
}
