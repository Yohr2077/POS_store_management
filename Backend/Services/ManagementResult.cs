namespace Backend.Services;

public enum ManagementError
{
    None,
    NotFound,
    InvalidEmail,
    InvalidPassword,
    InvalidRole,
    InvalidRequest,
    Conflict,
    LastActiveAdmin,
    SelfPasswordReset,
    AdminLockUnavailable,
    EmployeeNotFound,
    EmployeeInactive,
    EmployeeAlreadyHasAccount
}

public sealed record ManagementResult<T>(T? Value, ManagementError Error)
{
    public static ManagementResult<T> Success(T value) => new(value, ManagementError.None);

    public static ManagementResult<T> Failure(ManagementError error) => new(default, error);
}
