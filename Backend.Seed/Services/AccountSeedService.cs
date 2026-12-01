using Backend.Models;
using Backend.Repositories;
using Backend.Security;
using Backend.Seeding;
using Microsoft.AspNetCore.Identity;

namespace Backend.Seed.Services;

public sealed class AccountSeedService(
    IAccountSeedRepository repository,
    IPasswordHasher<User> passwordHasher) : IAccountSeedService
{
    public async Task<AccountSeedResult> CreateAsync(
        string email,
        string password,
        Guid employeeId,
        bool createEmployee,
        CancellationToken cancellationToken = default)
    {
        if (employeeId == Guid.Empty)
        {
            return new(AccountSeedStatus.InvalidEmployeeId, employeeId);
        }

        var canonicalEmail = AccountCredentialPolicy.CanonicalizeEmail(email);
        if (!AccountCredentialPolicy.IsValidEmail(canonicalEmail))
        {
            return new(AccountSeedStatus.InvalidEmail, employeeId);
        }

        if (!AccountCredentialPolicy.IsValidPassword(password))
        {
            return new(AccountSeedStatus.InvalidPassword, employeeId);
        }

        var user = new User
        {
            UserId = Guid.NewGuid(),
            EmployeeId = employeeId,
            Email = canonicalEmail,
            IsActive = true
        };
        user.PasswordHash = passwordHasher.HashPassword(user, password);

        return await repository.CreateAsync(user, createEmployee, cancellationToken);
    }
}
