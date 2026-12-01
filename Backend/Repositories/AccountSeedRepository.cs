using System.Data;
using Backend.Data;
using Backend.Models;
using Backend.Seeding;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace Backend.Repositories;

public sealed class AccountSeedRepository(AppDbContext dbContext) : IAccountSeedRepository
{
    private const string AdminRoleCode = "ADMIN";

    public async Task<AccountSeedResult> CreateAsync(
        User user,
        bool createEmployee,
        CancellationToken cancellationToken = default)
    {
        await using var transaction = await dbContext.Database.BeginTransactionAsync(
            IsolationLevel.Serializable,
            cancellationToken);

        try
        {
            if (dbContext.Database.ProviderName == "Microsoft.EntityFrameworkCore.SqlServer"
                && !await HasRequiredSchemaAsync(cancellationToken))
            {
                return new(AccountSeedStatus.DatabaseSchemaNotReady, user.EmployeeId);
            }

            var adminRole = await dbContext.Roles.SingleOrDefaultAsync(
                role => role.RoleCode == AdminRoleCode,
                cancellationToken);

            if (adminRole is null
                || !string.Equals(adminRole.RoleCode, AdminRoleCode, StringComparison.Ordinal))
            {
                return new(AccountSeedStatus.AdminRoleNotFound, user.EmployeeId);
            }

            if (!adminRole.IsActive)
            {
                return new(AccountSeedStatus.AdminRoleInactive, user.EmployeeId);
            }

            if (!adminRole.IsSystemRole)
            {
                return new(AccountSeedStatus.AdminRoleNotSystemRole, user.EmployeeId);
            }

            user.RoleId = adminRole.RoleId;

            if (await dbContext.Users.AnyAsync(
                    existing => existing.Email == user.Email,
                    cancellationToken))
            {
                return new(AccountSeedStatus.EmailAlreadyExists, user.EmployeeId);
            }

            var employeeExists = await dbContext.Employees.AnyAsync(
                employee => employee.EmployeeId == user.EmployeeId,
                cancellationToken);

            if (createEmployee && employeeExists)
            {
                return new(AccountSeedStatus.EmployeeAlreadyExists, user.EmployeeId);
            }

            if (!createEmployee && !employeeExists)
            {
                return new(AccountSeedStatus.EmployeeNotFound, user.EmployeeId);
            }

            if (await dbContext.Users.AnyAsync(
                    existing => existing.EmployeeId == user.EmployeeId,
                    cancellationToken))
            {
                return new(AccountSeedStatus.EmployeeAlreadyHasUser, user.EmployeeId);
            }

            if (createEmployee)
            {
                dbContext.Employees.Add(new Employee
                {
                    EmployeeId = user.EmployeeId
                });
            }

            dbContext.Users.Add(user);

            await dbContext.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return new(AccountSeedStatus.Created, user.EmployeeId, user.UserId);
        }
        catch
        {
            await transaction.RollbackAsync(CancellationToken.None);
            dbContext.ChangeTracker.Clear();
            throw;
        }
    }

    private async Task<bool> HasRequiredSchemaAsync(CancellationToken cancellationToken)
    {
        await using var command = dbContext.Database.GetDbConnection().CreateCommand();
        command.Transaction = dbContext.Database.CurrentTransaction?.GetDbTransaction();
        command.CommandText = """
            SELECT CASE WHEN
                OBJECT_ID(N'dbo.Users', N'U') IS NOT NULL
                AND OBJECT_ID(N'dbo.Roles', N'U') IS NOT NULL
                AND EXISTS (
                    SELECT 1
                    FROM sys.indexes
                    WHERE object_id = OBJECT_ID(N'dbo.Users', N'U')
                      AND name = N'IX_Users_Email'
                      AND is_unique = 1
                )
                AND EXISTS (
                    SELECT 1
                    FROM sys.indexes
                    WHERE object_id = OBJECT_ID(N'dbo.Users', N'U')
                      AND name = N'IX_Users_EmployeeId'
                      AND is_unique = 1
                )
                AND EXISTS (
                    SELECT 1
                    FROM sys.indexes
                    WHERE object_id = OBJECT_ID(N'dbo.Roles', N'U')
                      AND name = N'IX_Roles_RoleCode'
                      AND is_unique = 1
                )
                AND EXISTS (
                    SELECT 1
                    FROM sys.columns
                    WHERE object_id = OBJECT_ID(N'dbo.Users', N'U')
                      AND name = N'RoleId'
                      AND is_nullable = 0
                )
                AND EXISTS (
                    SELECT 1
                    FROM sys.indexes
                    WHERE object_id = OBJECT_ID(N'dbo.Users', N'U')
                      AND name = N'IX_Users_RoleId'
                      AND is_unique = 0
                )
                AND EXISTS (
                    SELECT 1
                    FROM sys.foreign_keys
                    WHERE parent_object_id = OBJECT_ID(N'dbo.Users', N'U')
                      AND referenced_object_id = OBJECT_ID(N'dbo.Roles', N'U')
                      AND name = N'FK_Users_Roles_RoleId'
                      AND delete_referential_action_desc = N'NO_ACTION'
                      AND is_disabled = 0
                )
                AND (
                    SELECT COUNT(*)
                    FROM sys.columns
                    WHERE object_id = OBJECT_ID(N'dbo.Roles', N'U')
                      AND name IN (N'RoleId', N'RoleCode', N'RoleName', N'Description', N'IsSystemRole', N'IsActive')
                ) = 6
            THEN 1 ELSE 0 END;
            """;

        var result = await command.ExecuteScalarAsync(cancellationToken);
        return result is not null && Convert.ToInt32(result) == 1;
    }
}
