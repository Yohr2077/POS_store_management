using Microsoft.Extensions.Options;

namespace Backend.Options;

public sealed class JwtOptionsValidator : IValidateOptions<JwtOptions>
{
    public ValidateOptionsResult Validate(string? name, JwtOptions options)
    {
        if (string.IsNullOrWhiteSpace(options.SigningKey))
        {
            return ValidateOptionsResult.Fail("JWT signing key is not configured.");
        }

        byte[] keyBytes;
        try
        {
            keyBytes = Convert.FromBase64String(options.SigningKey);
        }
        catch (FormatException)
        {
            return ValidateOptionsResult.Fail("JWT signing key must be valid Base64.");
        }

        if (keyBytes.Length < 32)
        {
            return ValidateOptionsResult.Fail(
                "JWT signing key must decode to at least 32 bytes.");
        }

        return ValidateOptionsResult.Success;
    }
}
