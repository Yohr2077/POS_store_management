namespace Backend.Seeding;

public enum AccountSeedStatus
{
    Created,
    InvalidEmail,
    InvalidPassword,
    InvalidEmployeeId,
    AdminRoleNotFound,
    AdminRoleInactive,
    AdminRoleNotSystemRole,
    EmailAlreadyExists,
    EmployeeNotFound,
    EmployeeAlreadyExists,
    EmployeeAlreadyHasUser,
    DatabaseSchemaNotReady
}

public sealed record AccountSeedResult(
    AccountSeedStatus Status,
    Guid EmployeeId,
    Guid? UserId = null);
