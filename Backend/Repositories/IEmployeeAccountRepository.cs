using Backend.Models;

namespace Backend.Repositories;

public interface IEmployeeAccountRepository
{
    Task<(IReadOnlyList<Employee> Items, int TotalItems)> GetEmployeesPageAsync(
        int skip,
        int take,
        CancellationToken cancellationToken);

    Task<Employee?> GetEmployeeByIdAsync(
        Guid employeeId,
        CancellationToken cancellationToken);

    Task<(IReadOnlyList<User> Items, int TotalItems)> GetAccountsPageAsync(
        int skip,
        int take,
        CancellationToken cancellationToken);

    /// <summary>Active employees that have no linked User (read-only).</summary>
    Task<(IReadOnlyList<Employee> Items, int TotalItems)> GetAvailableEmployeesPageAsync(
        int skip,
        int take,
        CancellationToken cancellationToken);

    Task<bool> EmployeeHasUserAsync(
        Guid employeeId,
        CancellationToken cancellationToken);

    Task<Employee?> GetEmployeeWithAccountByIdAsync(
        Guid employeeId,
        CancellationToken cancellationToken);

    Task<User?> GetUserWithEmployeeAndRoleByIdAsync(
        Guid userId,
        CancellationToken cancellationToken);

    Task<Role?> GetValidSystemRoleByCodeAsync(
        string roleCode,
        CancellationToken cancellationToken);

    Task<bool> EmailExistsAsync(
        string canonicalEmail,
        Guid? exceptUserId,
        CancellationToken cancellationToken);

    Task<int> CountOtherActiveAdminsAsync(
        Guid exceptUserId,
        CancellationToken cancellationToken);

    Task<bool> AcquireAdminMutationLockAsync(CancellationToken cancellationToken);

    void AddEmployee(Employee employee);

    void AddUser(User user);

    Task<int> SaveChangesAsync(CancellationToken cancellationToken);
}
