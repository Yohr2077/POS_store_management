using System.ComponentModel.DataAnnotations;

namespace Backend.Security;

public static class AccountCredentialPolicy
{
    private static readonly EmailAddressAttribute EmailAddressValidator = new();

    public static string CanonicalizeEmail(string email)
    {
        ArgumentNullException.ThrowIfNull(email);
        return email.Trim().ToLowerInvariant();
    }

    public static bool IsValidEmail(string canonicalEmail)
    {
        ArgumentNullException.ThrowIfNull(canonicalEmail);
        return canonicalEmail.Length <= 254
            && EmailAddressValidator.IsValid(canonicalEmail);
    }

    public static bool IsValidPassword(string password)
    {
        ArgumentNullException.ThrowIfNull(password);
        if (password.Length is < 15 or > 128)
        {
            return false;
        }

        foreach (var character in password)
        {
            if (character is not (
                >= 'A' and <= 'Z'
                or >= 'a' and <= 'z'
                or >= '0' and <= '9'
                or >= '!' and <= '/'
                or >= ':' and <= '@'
                or >= '[' and <= '`'
                or >= '{' and <= '~'))
            {
                return false;
            }
        }

        return true;
    }
}
