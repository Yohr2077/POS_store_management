using Backend.DTOs.Employees;

namespace Backend.Services;

public interface IEmployeeManagementService
{
    Task<EmployeePageResponse> GetPageAsync(
        int page,
        int pageSize,
        CancellationToken cancellationToken);

    Task<EmployeeResponse?> GetByIdAsync(
        Guid employeeId,
        CancellationToken cancellationToken);

    Task<ManagementResult<EmployeeResponse>> CreateAsync(
        CreateEmployeeRequest request,
        CancellationToken cancellationToken);

    Task<ManagementResult<EmployeeResponse>> UpdateProfileAsync(
        Guid employeeId,
        UpdateEmployeeRequest request,
        CancellationToken cancellationToken);

    Task<ManagementResult<EmployeeResponse>> SetActiveAsync(
        Guid employeeId,
        bool isActive,
        CancellationToken cancellationToken);
}
