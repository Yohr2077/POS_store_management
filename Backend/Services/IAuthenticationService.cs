using Backend.DTOs.Auth;

namespace Backend.Services;

public interface IAuthenticationService
{
    Task<LoginResponseDto?> LoginAsync(
        string email,
        string password,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Returns the current email and role of the given (authenticated) user from the database,
    /// or null when the user no longer exists or is inactive.
    /// </summary>
    Task<CurrentUserDto?> GetCurrentUserAsync(
        Guid userId,
        CancellationToken cancellationToken = default);
}
