using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Backend.Models;
using Backend.Options;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace Backend.Services;

public sealed class AccessTokenService : IAccessTokenService
{
    private readonly SigningCredentials _signingCredentials;
    private readonly TimeProvider _timeProvider;

    public AccessTokenService(
        IOptions<JwtOptions> options,
        TimeProvider timeProvider)
    {
        var keyBytes = Convert.FromBase64String(options.Value.SigningKey!);
        var signingKey = new SymmetricSecurityKey(keyBytes);
        _signingCredentials = new SigningCredentials(
            signingKey,
            SecurityAlgorithms.HmacSha256);
        _timeProvider = timeProvider;
    }

    public AccessTokenResult CreateAccessToken(User user)
    {
        ArgumentNullException.ThrowIfNull(user);

        if (user.UserId == Guid.Empty)
        {
            throw new ArgumentException("User must have a non-empty ID.", nameof(user));
        }

        if (string.IsNullOrWhiteSpace(user.Email))
        {
            throw new ArgumentException("User must have an Email.", nameof(user));
        }

        var issuedAt = _timeProvider.GetUtcNow();
        var expiresAt = issuedAt.AddSeconds(JwtOptions.AccessTokenLifetimeSeconds);
        var claims = new[]
        {
            new Claim(JwtRegisteredClaimNames.Sub, user.UserId.ToString("D")),
            new Claim(JwtRegisteredClaimNames.Email, user.Email)
        };
        var payload = new JwtPayload(
            JwtOptions.Issuer,
            JwtOptions.Audience,
            claims,
            null,
            expiresAt.UtcDateTime,
            issuedAt.UtcDateTime);
        var jwt = new JwtSecurityToken(
            new JwtHeader(_signingCredentials),
            payload);
        var accessToken = new JwtSecurityTokenHandler().WriteToken(jwt);

        return new AccessTokenResult(
            accessToken,
            JwtOptions.TokenType,
            JwtOptions.AccessTokenLifetimeSeconds);
    }
}
