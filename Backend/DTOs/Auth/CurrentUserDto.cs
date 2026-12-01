namespace Backend.DTOs.Auth;

/// <summary>
/// The signed-in account as returned by GET /api/v1/auth/me. Both values are read from the
/// database on each request; RoleCode is the User's current Role, not a JWT claim.
/// </summary>
public sealed class CurrentUserDto
{
    public required string Email { get; init; }

    public required string RoleCode { get; init; }
}
