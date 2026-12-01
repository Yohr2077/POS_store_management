using Backend.Authorization;
using Backend.Data;
using Backend.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace Backend.Repositories;

public sealed class EmployeeAccountRepository(AppDbContext dbContext)
    : IEmployeeAccountRepository
{
    public async Task<(IReadOnlyList<Employee> Items, int TotalItems)> GetEmployeesPageAsync(
        int skip,
        int take,
        CancellationToken cancellationToken)
    {
        var query = dbContext.Employees.AsNoTracking();
        var totalItems = await query.CountAsync(cancellationToken);
        // The linked User is joined in the same query only to report HasAccount; no account data
        // is returned by the employee API.
        var items = await query
            .Include(employee => employee.User)
            .OrderBy(employee => employee.FullName)
            .ThenBy(employee => employee.EmployeeId)
            .Skip(skip)
            .Take(take)
            .ToListAsync(cancellationToken);
        return (items, totalItems);
    }

    public Task<Employee?> GetEmployeeByIdAsync(
        Guid employeeId,
        CancellationToken cancellationToken)
    {
        return dbContext.Employees
            .Include(employee => employee.User)
            .SingleOrDefaultAsync(
                employee => employee.EmployeeId == employeeId,
                cancellationToken);
    }

    public async Task<(IReadOnlyList<User> Items, int TotalItems)> GetAccountsPageAsync(
        int skip,
        int take,
        CancellationToken cancellationToken)
    {
        var query = dbContext.Users.AsNoTracking();
        var totalItems = await query.CountAsync(cancellationToken);
        // Employee and Role are joined in the same query (no per-account lookups).
        var items = await query
            .Include(user => user.Employee)
            .Include(user => user.Role)
            .OrderBy(user => user.Email)
            .ThenBy(user => user.UserId)
            .Skip(skip)
            .Take(take)
            .ToListAsync(cancellationToken);
        return (items, totalItems);
    }

    public async Task<(IReadOnlyList<Employee> Items, int TotalItems)> GetAvailableEmployeesPageAsync(
        int skip,
        int take,
        CancellationToken cancellationToken)
    {
        // Same ordering as the employee list. The User navigation is only used in the filter
        // (NOT EXISTS); no account data is loaded.
        var query = dbContext.Employees
            .AsNoTracking()
            .Where(employee => employee.IsActive && employee.User == null);
        var totalItems = await query.CountAsync(cancellationToken);
        var items = await query
            .OrderBy(employee => employee.FullName)
            .ThenBy(employee => employee.EmployeeId)
            .Skip(skip)
            .Take(take)
            .ToListAsync(cancellationToken);
        return (items, totalItems);
    }

    public Task<bool> EmployeeHasUserAsync(
        Guid employeeId,
        CancellationToken cancellationToken)
    {
        return dbContext.Users.AnyAsync(
            user => user.EmployeeId == employeeId,
            cancellationToken);
    }

    public Task<Employee?> GetEmployeeWithAccountByIdAsync(
        Guid employeeId,
        CancellationToken cancellationToken)
    {
        return dbContext.Employees
            .Include(employee => employee.User)
            .ThenInclude(user => user!.Role)
            .SingleOrDefaultAsync(
                employee => employee.EmployeeId == employeeId,
                cancellationToken);
    }

    public Task<User?> GetUserWithEmployeeAndRoleByIdAsync(
        Guid userId,
        CancellationToken cancellationToken)
    {
        return dbContext.Users
            .Include(user => user.Employee)
            .Include(user => user.Role)
            .SingleOrDefaultAsync(
                user => user.UserId == userId,
                cancellationToken);
    }

    public Task<Role?> GetValidSystemRoleByCodeAsync(
        string roleCode,
        CancellationToken cancellationToken)
    {
        return dbContext.Roles.SingleOrDefaultAsync(
            role => role.RoleCode == roleCode
                && role.IsSystemRole
                && role.IsActive,
            cancellationToken);
    }

    public Task<bool> EmailExistsAsync(
        string canonicalEmail,
        Guid? exceptUserId,
        CancellationToken cancellationToken)
    {
        return dbContext.Users.AnyAsync(
            user => user.Email == canonicalEmail
                && (exceptUserId == null || user.UserId != exceptUserId),
            cancellationToken);
    }

    public Task<int> CountOtherActiveAdminsAsync(
        Guid exceptUserId,
        CancellationToken cancellationToken)
    {
        return dbContext.Users.CountAsync(
            user => user.UserId != exceptUserId
                && user.IsActive
                && user.Role.RoleCode == RoleAuthorizationPolicies.AdminRole,
            cancellationToken);
    }

    public async Task<bool> AcquireAdminMutationLockAsync(
        CancellationToken cancellationToken)
    {
        if (!dbContext.Database.IsSqlServer())
        {
            return true;
        }

        await using var command = dbContext.Database.GetDbConnection().CreateCommand();
        command.Transaction = dbContext.Database.CurrentTransaction?.GetDbTransaction();
        command.CommandText = """
            DECLARE @result int;
            EXEC @result = sys.sp_getapplock
                @Resource = N'BaoMart:ActiveAdminMutation',
                @LockMode = N'Exclusive',
                @LockOwner = N'Transaction',
                @LockTimeout = 10000;
            SELECT @result;
            """;

        var result = await command.ExecuteScalarAsync(cancellationToken);
        return result is int lockResult && lockResult >= 0;
    }

    public void AddEmployee(Employee employee) => dbContext.Employees.Add(employee);

    public void AddUser(User user) => dbContext.Users.Add(user);

    public Task<int> SaveChangesAsync(CancellationToken cancellationToken)
    {
        return dbContext.SaveChangesAsync(cancellationToken);
    }
}
