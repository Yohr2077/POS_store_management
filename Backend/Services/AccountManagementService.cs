using System.Data;
using Backend.Authorization;
using Backend.Data;
using Backend.DTOs.Accounts;
using Backend.Models;
using Backend.Repositories;
using Backend.Security;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Backend.Services;

public sealed class AccountManagementService(
    AppDbContext dbContext,
    IEmployeeAccountRepository repository,
    IPasswordHasher<User> passwordHasher) : IAccountManagementService
{
    /// <summary>Unique index on Users.EmployeeId (AppDbContext): at most one User per Employee.</summary>
    private const string UserEmployeeIdIndex = "IX_Users_EmployeeId";

    public async Task<AccountResponse?> GetByIdAsync(
        Guid userId,
        CancellationToken cancellationToken)
    {
        var user = await repository.GetUserWithEmployeeAndRoleByIdAsync(
            userId,
            cancellationToken);
        return user is null ? null : ToResponse(user);
    }

    public async Task<AccountPageResponse> GetPageAsync(
        int page,
        int pageSize,
        CancellationToken cancellationToken)
    {
        var skip = (int)Math.Min((long)(page - 1) * pageSize, int.MaxValue);
        var (items, totalItems) = await repository.GetAccountsPageAsync(
            skip,
            pageSize,
            cancellationToken);
        var totalPages = totalItems == 0
            ? 0
            : (int)Math.Ceiling((double)totalItems / pageSize);

        return new AccountPageResponse(
            items.Select(ToResponse).ToArray(),
            page,
            pageSize,
            totalItems,
            totalPages);
    }

    /// <summary>
    /// Active employees without a login account, for choosing the employee of a new account.
    /// This list is only a convenience: <see cref="CreateAsync"/> re-checks everything.
    /// </summary>
    public async Task<AvailableEmployeePageResponse> GetAvailableEmployeesPageAsync(
        int page,
        int pageSize,
        CancellationToken cancellationToken)
    {
        var skip = (int)Math.Min((long)(page - 1) * pageSize, int.MaxValue);
        var (items, totalItems) = await repository.GetAvailableEmployeesPageAsync(
            skip,
            pageSize,
            cancellationToken);
        var totalPages = totalItems == 0
            ? 0
            : (int)Math.Ceiling((double)totalItems / pageSize);

        return new AvailableEmployeePageResponse(
            items
                .Select(employee => new AvailableEmployeeResponse(
                    employee.EmployeeId,
                    employee.FullName,
                    employee.PhoneNumber))
                .ToArray(),
            page,
            pageSize,
            totalItems,
            totalPages);
    }

    /// <summary>
    /// Creates the login account for an existing, active Employee without an account, in one
    /// serializable transaction. Any failure leaves no User behind.
    /// </summary>
    public async Task<ManagementResult<AccountResponse>> CreateAsync(
        CreateAccountRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (request.EmployeeId == Guid.Empty)
        {
            return ManagementResult<AccountResponse>.Failure(ManagementError.InvalidRequest);
        }

        var canonicalEmail = AccountCredentialPolicy.CanonicalizeEmail(request.Email);
        if (!AccountCredentialPolicy.IsValidEmail(canonicalEmail))
        {
            return ManagementResult<AccountResponse>.Failure(ManagementError.InvalidEmail);
        }

        if (!AccountCredentialPolicy.IsValidPassword(request.Password))
        {
            return ManagementResult<AccountResponse>.Failure(ManagementError.InvalidPassword);
        }

        if (!IsAllowedRoleCode(request.RoleCode))
        {
            return ManagementResult<AccountResponse>.Failure(ManagementError.InvalidRole);
        }

        await using var transaction = await dbContext.Database.BeginTransactionAsync(
            IsolationLevel.Serializable,
            cancellationToken);
        try
        {
            var employee = await repository.GetEmployeeByIdAsync(
                request.EmployeeId,
                cancellationToken);
            if (employee is null)
            {
                return ManagementResult<AccountResponse>.Failure(ManagementError.EmployeeNotFound);
            }

            if (!employee.IsActive)
            {
                return ManagementResult<AccountResponse>.Failure(ManagementError.EmployeeInactive);
            }

            if (employee.User is not null
                || await repository.EmployeeHasUserAsync(employee.EmployeeId, cancellationToken))
            {
                return ManagementResult<AccountResponse>.Failure(
                    ManagementError.EmployeeAlreadyHasAccount);
            }

            if (await repository.EmailExistsAsync(
                canonicalEmail,
                exceptUserId: null,
                cancellationToken))
            {
                return ManagementResult<AccountResponse>.Failure(ManagementError.Conflict);
            }

            var role = await repository.GetValidSystemRoleByCodeAsync(
                request.RoleCode,
                cancellationToken);
            if (role is null)
            {
                return ManagementResult<AccountResponse>.Failure(ManagementError.InvalidRole);
            }

            var user = new User
            {
                UserId = Guid.NewGuid(),
                EmployeeId = employee.EmployeeId,
                RoleId = role.RoleId,
                Email = canonicalEmail,
                IsActive = true,
                Role = role,
                Employee = employee
            };
            user.PasswordHash = passwordHasher.HashPassword(user, request.Password);

            repository.AddUser(user);
            await repository.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return ManagementResult<AccountResponse>.Success(ToResponse(user));
        }
        catch (DbUpdateException exception)
            when (SqlServerUniqueConstraintErrors.IsUniqueViolation(exception))
        {
            // A concurrent request linked the Employee (IX_Users_EmployeeId) or took the email
            // (IX_Users_Email) first; the transaction is rolled back when it is disposed. Any
            // other or unidentifiable unique violation keeps the email conflict as before.
            return ManagementResult<AccountResponse>.Failure(
                SqlServerUniqueConstraintErrors.IsUniqueViolationOf(exception, UserEmployeeIdIndex)
                    ? ManagementError.EmployeeAlreadyHasAccount
                    : ManagementError.Conflict);
        }
    }

    public async Task<ManagementResult<AccountResponse>> UpdateEmailAsync(
        Guid userId,
        string email,
        CancellationToken cancellationToken)
    {
        var canonicalEmail = AccountCredentialPolicy.CanonicalizeEmail(email);
        if (!AccountCredentialPolicy.IsValidEmail(canonicalEmail))
        {
            return ManagementResult<AccountResponse>.Failure(ManagementError.InvalidEmail);
        }

        await using var transaction = await dbContext.Database.BeginTransactionAsync(
            IsolationLevel.Serializable,
            cancellationToken);
        var user = await repository.GetUserWithEmployeeAndRoleByIdAsync(
            userId,
            cancellationToken);
        if (user is null)
        {
            return ManagementResult<AccountResponse>.Failure(ManagementError.NotFound);
        }

        if (!string.Equals(user.Email, canonicalEmail, StringComparison.Ordinal)
            && await repository.EmailExistsAsync(
                canonicalEmail,
                exceptUserId: userId,
                cancellationToken))
        {
            return ManagementResult<AccountResponse>.Failure(ManagementError.Conflict);
        }

        user.Email = canonicalEmail;
        try
        {
            await repository.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch (DbUpdateException exception)
            when (SqlServerUniqueConstraintErrors.IsUniqueViolation(exception))
        {
            return ManagementResult<AccountResponse>.Failure(ManagementError.Conflict);
        }

        return ManagementResult<AccountResponse>.Success(ToResponse(user));
    }

    public async Task<ManagementResult<AccountResponse>> UpdateRoleAsync(
        Guid userId,
        string roleCode,
        CancellationToken cancellationToken)
    {
        if (!IsAllowedRoleCode(roleCode))
        {
            return ManagementResult<AccountResponse>.Failure(ManagementError.InvalidRole);
        }

        await using var transaction = await dbContext.Database.BeginTransactionAsync(
            IsolationLevel.Serializable,
            cancellationToken);
        if (!await repository.AcquireAdminMutationLockAsync(cancellationToken))
        {
            return ManagementResult<AccountResponse>.Failure(
                ManagementError.AdminLockUnavailable);
        }

        var user = await repository.GetUserWithEmployeeAndRoleByIdAsync(
            userId,
            cancellationToken);
        if (user is null)
        {
            return ManagementResult<AccountResponse>.Failure(ManagementError.NotFound);
        }

        var role = await repository.GetValidSystemRoleByCodeAsync(
            roleCode,
            cancellationToken);
        if (role is null)
        {
            return ManagementResult<AccountResponse>.Failure(ManagementError.InvalidRole);
        }

        if (user.IsActive
            && user.Role.RoleCode == RoleAuthorizationPolicies.AdminRole
            && role.RoleCode != RoleAuthorizationPolicies.AdminRole
            && await repository.CountOtherActiveAdminsAsync(
                user.UserId,
                cancellationToken) == 0)
        {
            return ManagementResult<AccountResponse>.Failure(
                ManagementError.LastActiveAdmin);
        }

        user.RoleId = role.RoleId;
        user.Role = role;
        await repository.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return ManagementResult<AccountResponse>.Success(ToResponse(user));
    }

    public async Task<ManagementResult<AccountResponse>> SetActiveAsync(
        Guid userId,
        bool isActive,
        CancellationToken cancellationToken)
    {
        await using var transaction = await dbContext.Database.BeginTransactionAsync(
            IsolationLevel.Serializable,
            cancellationToken);
        if (!await repository.AcquireAdminMutationLockAsync(cancellationToken))
        {
            return ManagementResult<AccountResponse>.Failure(
                ManagementError.AdminLockUnavailable);
        }

        var user = await repository.GetUserWithEmployeeAndRoleByIdAsync(
            userId,
            cancellationToken);
        if (user is null)
        {
            return ManagementResult<AccountResponse>.Failure(ManagementError.NotFound);
        }

        if (!isActive
            && user.IsActive
            && user.Role.RoleCode == RoleAuthorizationPolicies.AdminRole
            && await repository.CountOtherActiveAdminsAsync(
                user.UserId,
                cancellationToken) == 0)
        {
            return ManagementResult<AccountResponse>.Failure(
                ManagementError.LastActiveAdmin);
        }

        // Only the login account changes; Employee.IsActive is managed separately by MANAGER.
        user.IsActive = isActive;
        await repository.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return ManagementResult<AccountResponse>.Success(ToResponse(user));
    }

    public async Task<ManagementResult<bool>> ResetPasswordAsync(
        Guid userId,
        Guid actorUserId,
        string password,
        CancellationToken cancellationToken)
    {
        if (userId == actorUserId)
        {
            return ManagementResult<bool>.Failure(ManagementError.SelfPasswordReset);
        }

        if (!AccountCredentialPolicy.IsValidPassword(password))
        {
            return ManagementResult<bool>.Failure(ManagementError.InvalidPassword);
        }

        var user = await repository.GetUserWithEmployeeAndRoleByIdAsync(
            userId,
            cancellationToken);
        if (user is null)
        {
            return ManagementResult<bool>.Failure(ManagementError.NotFound);
        }

        user.PasswordHash = passwordHasher.HashPassword(user, password);
        await repository.SaveChangesAsync(cancellationToken);
        return ManagementResult<bool>.Success(true);
    }

    private static bool IsAllowedRoleCode(string roleCode)
    {
        return roleCode is RoleAuthorizationPolicies.AdminRole
            or RoleAuthorizationPolicies.ManagerRole
            or RoleAuthorizationPolicies.CashierRole
            or RoleAuthorizationPolicies.WarehouseStaffRole;
    }

    private static AccountResponse ToResponse(User user)
    {
        return new AccountResponse(
            user.UserId,
            user.EmployeeId,
            user.Employee.FullName,
            user.Email,
            user.Role.RoleCode,
            user.IsActive);
    }
}
