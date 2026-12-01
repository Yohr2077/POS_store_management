using Backend.DTOs.Accounts;

namespace Backend.Services;

public interface IAccountManagementService
{
    Task<AccountPageResponse> GetPageAsync(
        int page,
        int pageSize,
        CancellationToken cancellationToken);

    Task<AvailableEmployeePageResponse> GetAvailableEmployeesPageAsync(
        int page,
        int pageSize,
        CancellationToken cancellationToken);

    Task<ManagementResult<AccountResponse>> CreateAsync(
        CreateAccountRequest request,
        CancellationToken cancellationToken);

    Task<AccountResponse?> GetByIdAsync(
        Guid userId,
        CancellationToken cancellationToken);

    Task<ManagementResult<AccountResponse>> UpdateEmailAsync(
        Guid userId,
        string email,
        CancellationToken cancellationToken);

    Task<ManagementResult<AccountResponse>> UpdateRoleAsync(
        Guid userId,
        string roleCode,
        CancellationToken cancellationToken);

    Task<ManagementResult<AccountResponse>> SetActiveAsync(
        Guid userId,
        bool isActive,
        CancellationToken cancellationToken);

    Task<ManagementResult<bool>> ResetPasswordAsync(
        Guid userId,
        Guid actorUserId,
        string password,
        CancellationToken cancellationToken);
}
