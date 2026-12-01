using System.Text.Json;
using Backend.DTOs.Auth;
using Backend.Models;
using Backend.Repositories;
using Backend.Services;
using Microsoft.AspNetCore.Identity;

namespace Backend.Tests.Services;

public sealed class AuthenticationServiceTests
{
    [Fact]
    public async Task LoginCanonicalizesEmailAndPreservesPasswordExactly()
    {
        var user = CreateUser();
        var repository = new RecordingUserRepository(user);
        var passwordHasher = new RecordingPasswordHasher(
            PasswordVerificationResult.SuccessRehashNeeded);
        var tokenService = new RecordingAccessTokenService();
        var service = new AuthenticationService(repository, passwordHasher, tokenService);
        const string password = "  entered password unchanged  ";

        var response = await service.LoginAsync(
            "  Cashier@Example.COM ",
            password);

        Assert.NotNull(response);
        Assert.Equal("cashier@example.com", repository.RequestedEmail);
        Assert.Equal(password, passwordHasher.VerifiedPassword);
        Assert.Equal(user.PasswordHash, passwordHasher.VerifiedHash);
        Assert.Equal(1, passwordHasher.VerifyCallCount);
        Assert.Equal(0, passwordHasher.HashCallCount);
        Assert.Same(user, tokenService.User);
        Assert.Equal("test-access-token", response.AccessToken);
        Assert.Equal("Bearer", response.TokenType);
        Assert.Equal(1800, response.ExpiresIn);
        Assert.Equal("cashier@example.com", response.User.Email);
        Assert.Equal("unchanged-test-hash", user.PasswordHash);
        Assert.True(user.IsActive);

        using var json = JsonDocument.Parse(JsonSerializer.Serialize(
            response,
            new JsonSerializerOptions(JsonSerializerDefaults.Web)));
        var userProperties = json.RootElement.GetProperty("user")
            .EnumerateObject()
            .Select(property => property.Name)
            .ToArray();
        Assert.Equal(["email"], userProperties);
        Assert.False(json.RootElement.TryGetProperty("refreshToken", out _));
        Assert.False(json.RootElement.TryGetProperty("userId", out _));
        Assert.DoesNotContain("unchanged-test-hash", json.RootElement.GetRawText());
    }

    [Fact]
    public async Task MissingUserDisabledUserAndWrongPasswordAllFailWithoutIssuingToken()
    {
        var missingHasher = new RecordingPasswordHasher(PasswordVerificationResult.Success);
        var missingTokens = new RecordingAccessTokenService();
        var missingService = new AuthenticationService(
            new RecordingUserRepository(null),
            missingHasher,
            missingTokens);
        var missingResult = await missingService.LoginAsync(
            "cashier@example.com",
            "provided-password");

        var disabledUser = CreateUser();
        disabledUser.IsActive = false;
        var disabledHasher = new RecordingPasswordHasher(PasswordVerificationResult.Success);
        var disabledTokens = new RecordingAccessTokenService();
        var disabledService = new AuthenticationService(
            new RecordingUserRepository(disabledUser),
            disabledHasher,
            disabledTokens);
        var disabledResult = await disabledService.LoginAsync(
            "cashier@example.com",
            "provided-password");

        var wrongPasswordHasher = new RecordingPasswordHasher(
            PasswordVerificationResult.Failed);
        var wrongPasswordTokens = new RecordingAccessTokenService();
        var wrongPasswordService = new AuthenticationService(
            new RecordingUserRepository(CreateUser()),
            wrongPasswordHasher,
            wrongPasswordTokens);
        var wrongPasswordResult = await wrongPasswordService.LoginAsync(
            "cashier@example.com",
            "provided-password");

        Assert.Null(missingResult);
        Assert.Null(disabledResult);
        Assert.Null(wrongPasswordResult);
        Assert.Equal(0, missingHasher.VerifyCallCount);
        Assert.Equal(0, disabledHasher.VerifyCallCount);
        Assert.Equal(1, wrongPasswordHasher.VerifyCallCount);
        Assert.Equal(0, missingTokens.CallCount);
        Assert.Equal(0, disabledTokens.CallCount);
        Assert.Equal(0, wrongPasswordTokens.CallCount);
    }

    private static User CreateUser()
    {
        return new User
        {
            UserId = Guid.NewGuid(),
            EmployeeId = Guid.NewGuid(),
            Email = "cashier@example.com",
            PasswordHash = "unchanged-test-hash",
            IsActive = true
        };
    }

    private sealed class RecordingUserRepository(User? user) : IUserRepository
    {
        public string? RequestedEmail { get; private set; }

        public Task<User?> GetByEmailAsync(
            string canonicalEmail,
            CancellationToken cancellationToken = default)
        {
            RequestedEmail = canonicalEmail;
            return Task.FromResult(user);
        }

        public Task<User?> GetByIdAsync(
            Guid userId,
            CancellationToken cancellationToken = default)
        {
            throw new NotSupportedException();
        }

        public Task AddAsync(
            User userToAdd,
            CancellationToken cancellationToken = default)
        {
            throw new NotSupportedException();
        }
    }

    private sealed class RecordingPasswordHasher(
        PasswordVerificationResult result) : IPasswordHasher<User>
    {
        public string? VerifiedPassword { get; private set; }

        public string? VerifiedHash { get; private set; }

        public int VerifyCallCount { get; private set; }

        public int HashCallCount { get; private set; }

        public string HashPassword(User user, string password)
        {
            HashCallCount++;
            throw new NotSupportedException();
        }

        public PasswordVerificationResult VerifyHashedPassword(
            User user,
            string hashedPassword,
            string providedPassword)
        {
            VerifyCallCount++;
            VerifiedHash = hashedPassword;
            VerifiedPassword = providedPassword;
            return result;
        }
    }

    private sealed class RecordingAccessTokenService : IAccessTokenService
    {
        public int CallCount { get; private set; }

        public User? User { get; private set; }

        public AccessTokenResult CreateAccessToken(User user)
        {
            CallCount++;
            User = user;
            return new AccessTokenResult("test-access-token", "Bearer", 1800);
        }
    }
}
