using System.Globalization;
using System.IdentityModel.Tokens.Jwt;
using Backend.Authorization;
using Backend.Options;
using Backend.Services;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Backend.DependencyInjection;

public static class JwtServiceCollectionExtensions
{
    public static IServiceCollection AddJwtTokenServices(
        this IServiceCollection services)
    {
        services.AddSingleton<IValidateOptions<JwtOptions>, JwtOptionsValidator>();
        services.AddOptions<JwtOptions>()
            .BindConfiguration(JwtOptions.SectionName)
            .ValidateOnStart();
        services.AddSingleton<TimeProvider>(TimeProvider.System);
        services.AddSingleton<IAccessTokenService, AccessTokenService>();

        return services;
    }

    public static IServiceCollection AddJwtBearerAuthentication(
        this IServiceCollection services)
    {
        services
            .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer();

        services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
            .Configure<IOptions<JwtOptions>>((options, jwtOptions) =>
            {
                options.MapInboundClaims = false;
                options.SaveToken = false;
                options.TokenValidationParameters =
                    JwtTokenValidationParametersFactory.Create(jwtOptions.Value);
                options.Events = new JwtBearerEvents
                {
                    OnTokenValidated = ValidateAccessTokenClaimsAsync
                };
            });

        services.AddScoped<IAuthorizationHandler, RoleAuthorizationHandler>();
        services.AddAuthorization(options =>
        {
            options.FallbackPolicy = new AuthorizationPolicyBuilder()
                .RequireAuthenticatedUser()
                .Build();
            RoleAuthorizationPolicies.Configure(options);
        });

        return services;
    }

    private static Task ValidateAccessTokenClaimsAsync(
        TokenValidatedContext context)
    {
        var claims = context.Principal?.Claims.ToArray();
        if (claims is null)
        {
            context.Fail("The bearer token is invalid.");
            return Task.CompletedTask;
        }

        var allowedClaimTypes = new[]
        {
            JwtRegisteredClaimNames.Sub,
            JwtRegisteredClaimNames.Email,
            JwtRegisteredClaimNames.Iat,
            JwtRegisteredClaimNames.Exp,
            JwtRegisteredClaimNames.Iss,
            JwtRegisteredClaimNames.Aud
        };
        var subjectClaims = claims
            .Where(claim => claim.Type == JwtRegisteredClaimNames.Sub)
            .ToArray();
        var emailClaims = claims
            .Where(claim => claim.Type == JwtRegisteredClaimNames.Email)
            .ToArray();
        var issuedAtClaims = claims
            .Where(claim => claim.Type == JwtRegisteredClaimNames.Iat)
            .ToArray();

        var validSubject = subjectClaims.Length == 1
            && Guid.TryParseExact(subjectClaims[0].Value, "D", out var userId)
            && userId != Guid.Empty;
        var validEmail = emailClaims.Length == 1
            && !string.IsNullOrWhiteSpace(emailClaims[0].Value);
        var validIssuedAt = issuedAtClaims.Length == 1
            && long.TryParse(
                issuedAtClaims[0].Value,
                NumberStyles.None,
                CultureInfo.InvariantCulture,
                out _);
        var hasOnlyExpectedClaims = claims.All(
            claim => allowedClaimTypes.Contains(claim.Type, StringComparer.Ordinal));

        if (!validSubject || !validEmail || !validIssuedAt || !hasOnlyExpectedClaims)
        {
            context.Fail("The bearer token is invalid.");
        }

        return Task.CompletedTask;
    }
}
