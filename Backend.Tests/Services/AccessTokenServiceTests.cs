using System.Globalization;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Cryptography;
using Backend.Models;
using Backend.Options;
using Backend.Services;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace Backend.Tests.Services;

public sealed class AccessTokenServiceTests
{
    [Fact]
    public void CreatesAndValidatesHs256TokenWithExpectedClaimsAndLifetime()
    {
        var keyBytes = RandomNumberGenerator.GetBytes(32);
        var signingKey = Convert.ToBase64String(keyBytes);
        var issuedAt = DateTimeOffset.FromUnixTimeSeconds(
            DateTimeOffset.UtcNow.ToUnixTimeSeconds());
        var userId = Guid.NewGuid();
        var user = new User
        {
            UserId = userId,
            Email = " Cashier@Example.COM ",
            PasswordHash = "test-only-hash"
        };
        var service = CreateService(signingKey, issuedAt);

        var result = service.CreateAccessToken(user);
        var handler = new JwtSecurityTokenHandler
        {
            MapInboundClaims = false
        };
        var jwt = handler.ReadJwtToken(result.AccessToken);

        Assert.Equal(JwtOptions.TokenType, result.TokenType);
        Assert.Equal(JwtOptions.AccessTokenLifetimeSeconds, result.ExpiresIn);
        Assert.Equal(JwtOptions.Issuer, jwt.Issuer);
        Assert.Equal(JwtOptions.Audience, Assert.Single(jwt.Audiences));
        Assert.Equal(SecurityAlgorithms.HmacSha256, jwt.Header.Alg);
        Assert.Equal(userId.ToString("D"), jwt.Subject);
        Assert.Equal("cashier@example.com", jwt.Claims.Single(
            claim => claim.Type == JwtRegisteredClaimNames.Email).Value);
        Assert.Equal(
            new[]
            {
                JwtRegisteredClaimNames.Sub,
                JwtRegisteredClaimNames.Email,
                JwtRegisteredClaimNames.Iat,
                JwtRegisteredClaimNames.Exp,
                JwtRegisteredClaimNames.Iss,
                JwtRegisteredClaimNames.Aud
            }.OrderBy(type => type),
            jwt.Claims.Select(claim => claim.Type).OrderBy(type => type));

        var issuedAtUnix = Convert.ToInt64(
            jwt.Payload[JwtRegisteredClaimNames.Iat],
            CultureInfo.InvariantCulture);
        var expiresUnix = Convert.ToInt64(
            jwt.Payload[JwtRegisteredClaimNames.Exp],
            CultureInfo.InvariantCulture);
        Assert.Equal(issuedAt.ToUnixTimeSeconds(), issuedAtUnix);
        Assert.Equal(JwtOptions.AccessTokenLifetimeSeconds, expiresUnix - issuedAtUnix);
        Assert.DoesNotContain(jwt.Claims, claim =>
            claim.Type is "role"
                or "roles"
                or "refresh_token"
                or nameof(User.PasswordHash));
        Assert.Equal(TimeSpan.Zero, JwtOptions.ClockSkew);

        var validationParameters = JwtTokenValidationParametersFactory.Create(
            new JwtOptions { SigningKey = signingKey });
        Assert.Equal(TimeSpan.Zero, validationParameters.ClockSkew);
        var principal = handler.ValidateToken(
            result.AccessToken,
            validationParameters,
            out var validatedToken);

        Assert.Equal(userId.ToString("D"), principal.FindFirst(
            JwtRegisteredClaimNames.Sub)!.Value);
        Assert.IsType<JwtSecurityToken>(validatedToken);
    }

    [Fact]
    public void TokenCannotBeValidatedWithDifferentSigningKey()
    {
        var signingKey = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
        var wrongKey = RandomNumberGenerator.GetBytes(32);
        var user = new User
        {
            UserId = Guid.NewGuid(),
            Email = "cashier@example.com",
            PasswordHash = "test-only-hash"
        };
        var service = CreateService(signingKey, DateTimeOffset.UtcNow);
        var token = service.CreateAccessToken(user).AccessToken;

        var validationParameters = JwtTokenValidationParametersFactory.Create(
            new JwtOptions { SigningKey = signingKey });
        validationParameters.IssuerSigningKey = new SymmetricSecurityKey(wrongKey);

        Assert.Throws<SecurityTokenSignatureKeyNotFoundException>(() =>
            new JwtSecurityTokenHandler().ValidateToken(
                token,
                validationParameters,
                out _));
    }

    private static AccessTokenService CreateService(
        string signingKey,
        DateTimeOffset issuedAt)
    {
        return new AccessTokenService(
            Microsoft.Extensions.Options.Options.Create(
                new JwtOptions { SigningKey = signingKey }),
            new FixedTimeProvider(issuedAt));
    }

    private sealed class FixedTimeProvider(DateTimeOffset utcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => utcNow;
    }
}
