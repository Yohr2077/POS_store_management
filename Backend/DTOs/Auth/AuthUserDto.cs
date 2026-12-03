/namespace Backend.DTOs.Auth;

/// <summary>
/// Authentication response fields confirmed for the current contract.
/// User ID, employee display name, and role data are deferred until their
/// types and authorization model are approved.
/// </summary>
public sealed class AuthUserDto
{
    public required string Email { get; init; }
}
