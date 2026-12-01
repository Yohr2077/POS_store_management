using Backend.Seeding;

namespace Backend.Seed.Services;

public interface IAccountSeedService
{
    Task<AccountSeedResult> CreateAsync(
        string email,
        string password,
        Guid employeeId,
        bool createEmployee,
        CancellationToken cancellationToken = default);
}
