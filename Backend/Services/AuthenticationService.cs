using Backend.DTOs.Auth;
using Backend.Models;
using Backend.Repositories;
using Microsoft.AspNetCore.Identity;

namespace Backend.Services;

public sealed class AuthenticationService(
    IUserRepository userRepository,
    IPasswordHasher<User> passwordHasher,
    IAccessTokenService accessTokenService) : IAuthenticationService
{
    public async Task<LoginResponseDto?> LoginAsync(
        string email,
        string password,
        CancellationToken cancellationToken = default)
    {
        var canonicalEmail = email.Trim().ToLowerInvariant();
        var user = await userRepository.GetByEmailAsync(
            canonicalEmail,
            cancellationToken);

        if (user is null || !user.IsActive)
        {
            return null;
        }

        var verificationResult = passwordHasher.VerifyHashedPassword(
            user,
            user.PasswordHash,
            password);
        if (verificationResult == PasswordVerificationResult.Failed)
        {
            return null;
        }

        var token = accessTokenService.CreateAccessToken(user);
        return new LoginResponseDto
        {
            AccessToken = token.AccessToken,
            TokenType = token.TokenType,
            ExpiresIn = token.ExpiresIn,
            User = new AuthUserDto { Email = user.Email }
        };
    }

    public async Task<CurrentUserDto?> GetCurrentUserAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        if (userId == Guid.Empty)
        {
            return null;
        }

        var user = await userRepository.GetByIdAsync(userId, cancellationToken);

        // Same rule as login: a missing or inactive account is not an authenticated identity.
        if (user is null || !user.IsActive || user.Role is null)
        {
            return null;
        }

        return new CurrentUserDto
        {
            Email = user.Email,
            RoleCode = user.Role.RoleCode
        };
    }
}
