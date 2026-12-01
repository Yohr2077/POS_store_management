using Microsoft.AspNetCore.Authorization;

namespace Backend.Authorization;

public sealed class RoleRequirement : IAuthorizationRequirement
{
    public RoleRequirement(params string[] allowedRoleCodes)
    {
        ArgumentNullException.ThrowIfNull(allowedRoleCodes);
        if (allowedRoleCodes.Length == 0)
        {
            throw new ArgumentException(
                "At least one role code must be allowed.",
                nameof(allowedRoleCodes));
        }

        AllowedRoleCodes = Array.AsReadOnly(allowedRoleCodes.ToArray());
    }

    public IReadOnlyList<string> AllowedRoleCodes { get; }
}
