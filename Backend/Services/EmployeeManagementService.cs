using Backend.DTOs.Employees;
using Backend.Models;
using Backend.Repositories;

namespace Backend.Services;

/// <summary>
/// Employee profile management (MANAGER). It never creates, reads or changes a login account:
/// an Employee may exist without a User, and Employee.IsActive is independent of User.IsActive.
/// </summary>
public sealed class EmployeeManagementService(
    IEmployeeAccountRepository repository) : IEmployeeManagementService
{
    public async Task<EmployeePageResponse> GetPageAsync(
        int page,
        int pageSize,
        CancellationToken cancellationToken)
    {
        var skip = (int)Math.Min((long)(page - 1) * pageSize, int.MaxValue);
        var (items, totalItems) = await repository.GetEmployeesPageAsync(
            skip,
            pageSize,
            cancellationToken);
        var totalPages = totalItems == 0
            ? 0
            : (int)Math.Ceiling((double)totalItems / pageSize);

        return new EmployeePageResponse(
            items.Select(ToResponse).ToArray(),
            page,
            pageSize,
            totalItems,
            totalPages);
    }

    public async Task<EmployeeResponse?> GetByIdAsync(
        Guid employeeId,
        CancellationToken cancellationToken)
    {
        var employee = await repository.GetEmployeeByIdAsync(
            employeeId,
            cancellationToken);
        return employee is null ? null : ToResponse(employee);
    }

    /// <summary>Creates only the Employee profile; no User is created.</summary>
    public async Task<ManagementResult<EmployeeResponse>> CreateAsync(
        CreateEmployeeRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (!IsValidProfile(request.FullName, request.PhoneNumber))
        {
            return ManagementResult<EmployeeResponse>.Failure(ManagementError.InvalidRequest);
        }

        var employee = new Employee
        {
            EmployeeId = Guid.NewGuid(),
            FullName = request.FullName,
            PhoneNumber = request.PhoneNumber,
            IsActive = true
        };

        repository.AddEmployee(employee);
        await repository.SaveChangesAsync(cancellationToken);
        return ManagementResult<EmployeeResponse>.Success(ToResponse(employee));
    }

    public async Task<ManagementResult<EmployeeResponse>> UpdateProfileAsync(
        Guid employeeId,
        UpdateEmployeeRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (!IsValidProfile(request.FullName, request.PhoneNumber))
        {
            return ManagementResult<EmployeeResponse>.Failure(ManagementError.InvalidRequest);
        }

        var employee = await repository.GetEmployeeByIdAsync(
            employeeId,
            cancellationToken);
        if (employee is null)
        {
            return ManagementResult<EmployeeResponse>.Failure(ManagementError.NotFound);
        }

        employee.FullName = request.FullName;
        employee.PhoneNumber = request.PhoneNumber;
        await repository.SaveChangesAsync(cancellationToken);
        return ManagementResult<EmployeeResponse>.Success(ToResponse(employee));
    }

    /// <summary>
    /// Changes only Employee.IsActive. The linked User (if any) is not touched, so this can never
    /// disable a login account (including the last active ADMIN). POS still refuses an inactive
    /// Employee.
    /// </summary>
    public async Task<ManagementResult<EmployeeResponse>> SetActiveAsync(
        Guid employeeId,
        bool isActive,
        CancellationToken cancellationToken)
    {
        var employee = await repository.GetEmployeeByIdAsync(
            employeeId,
            cancellationToken);
        if (employee is null)
        {
            return ManagementResult<EmployeeResponse>.Failure(ManagementError.NotFound);
        }

        employee.IsActive = isActive;
        await repository.SaveChangesAsync(cancellationToken);
        return ManagementResult<EmployeeResponse>.Success(ToResponse(employee));
    }

    private static bool IsValidProfile(string fullName, string? phoneNumber)
    {
        return !string.IsNullOrWhiteSpace(fullName)
            && fullName.Length <= 150
            && (phoneNumber is null || phoneNumber.Length <= 20);
    }

    private static EmployeeResponse ToResponse(Employee employee)
    {
        return new EmployeeResponse(
            employee.EmployeeId,
            employee.FullName,
            employee.PhoneNumber,
            employee.IsActive,
            employee.User is not null);
    }
}
