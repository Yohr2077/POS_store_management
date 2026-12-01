using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace Backend.Options;

public static class JwtTokenValidationParametersFactory
{
    public static TokenValidationParameters Create(JwtOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        var validation = new JwtOptionsValidator().Validate(
            JwtOptions.SectionName,
            options);
        if (!validation.Succeeded)
        {
            throw new OptionsValidationException(
                JwtOptions.SectionName,
                typeof(JwtOptions),
                validation.Failures);
        }

        var keyBytes = Convert.FromBase64String(options.SigningKey!);
        return new TokenValidationParameters
        {
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(keyBytes),
            ValidateIssuer = true,
            ValidIssuer = JwtOptions.Issuer,
            ValidateAudience = true,
            ValidAudience = JwtOptions.Audience,
            ValidateLifetime = true,
            RequireExpirationTime = true,
            RequireSignedTokens = true,
            ClockSkew = JwtOptions.ClockSkew,
            ValidAlgorithms = [SecurityAlgorithms.HmacSha256]
        };
    }
}
