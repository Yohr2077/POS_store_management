using System.IdentityModel.Tokens.Jwt;
using Backend.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;

namespace Backend.Authorization;

public sealed class RoleAuthorizationHandler(AppDbContext dbContext)
    : AuthorizationHandler<RoleRequirement>
{
    protected override async Task HandleRequirementAsync(
        AuthorizationHandlerContext context,
        RoleRequirement requirement)
    {
        var subjectClaims = context.User
            .FindAll(JwtRegisteredClaimNames.Sub)
            .ToArray();
        if (subjectClaims.Length != 1
            || !Guid.TryParseExact(subjectClaims[0].Value, "D", out var userId)
            || userId == Guid.Empty)
        {
            return;
        }

        var assignedRole = await dbContext.Users
            .AsNoTracking()
            .Where(user => user.UserId == userId)
            .Select(user => new
            {
                user.Role.RoleCode,
                user.Role.IsActive,
                user.Role.IsSystemRole
            })
            .SingleOrDefaultAsync();

        if (assignedRole is { IsActive: true, IsSystemRole: true }
            && requirement.AllowedRoleCodes.Contains(
                assignedRole.RoleCode,
                StringComparer.Ordinal))
        {
            context.Succeed(requirement);
        }
    }
}
