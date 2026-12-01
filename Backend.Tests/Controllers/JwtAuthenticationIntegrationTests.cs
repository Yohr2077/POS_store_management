using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Json;
using Backend.Controllers;
using Backend.Data;
using Backend.DependencyInjection;
using Backend.DTOs.Auth;
using Backend.ExceptionHandling;
using Backend.Models;
using Backend.Options;
using Backend.Services;
using Backend.Tests.Helpers;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;

namespace Backend.Tests.Controllers;

public sealed class JwtAuthenticationIntegrationTests
{
    [Fact]
    public async Task LoginAndHealthArePublic()
    {
        await using var application = await CreateApplicationAsync(
            RandomNumberGenerator.GetBytes(32));
        using var client = application.GetTestClient();

        var loginResponse = await client.PostAsJsonAsync(
            "/api/v1/auth/login",
            new { email = "cashier@example.com", password = "test-password" });
        var healthResponse = await client.GetAsync("/api/v1/health");

        Assert.Equal(HttpStatusCode.OK, loginResponse.StatusCode);
        Assert.Equal(HttpStatusCode.OK, healthResponse.StatusCode);
    }

    [Fact]
    public async Task UnauthenticatedRequestToBusinessEndpointReturns401()
    {
        await using var application = await CreateApplicationAsync(
            RandomNumberGenerator.GetBytes(32));
        using var client = application.GetTestClient();

        var response = await client.GetAsync("/test-business");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task ValidAccessTokenAuthenticatesBusinessEndpointWithOnlyExpectedClaims()
    {
        await using var application = await CreateApplicationAsync(
            RandomNumberGenerator.GetBytes(32));
        using var client = application.GetTestClient();
        var tokenService = application.Services.GetRequiredService<IAccessTokenService>();
        var token = tokenService.CreateAccessToken(new User
        {
            UserId = Guid.NewGuid(),
            EmployeeId = Guid.NewGuid(),
            Email = "cashier@example.com",
            PasswordHash = "test-only-hash",
            IsActive = true
        }).AccessToken;
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", token);

        var response = await client.GetAsync("/test-business");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var claims = json.RootElement.GetProperty("claimTypes")
            .EnumerateArray()
            .Select(claim => claim.GetString())
            .OfType<string>()
            .ToHashSet(StringComparer.Ordinal);
        Assert.Equal(
            new[]
            {
                JwtRegisteredClaimNames.Sub,
                JwtRegisteredClaimNames.Email,
                JwtRegisteredClaimNames.Iat,
                JwtRegisteredClaimNames.Exp,
                JwtRegisteredClaimNames.Iss,
                JwtRegisteredClaimNames.Aud
            }.OrderBy(claim => claim, StringComparer.Ordinal),
            claims.OrderBy(claim => claim, StringComparer.Ordinal));
        Assert.DoesNotContain("PasswordHash", claims);
        Assert.DoesNotContain("role", claims);
        Assert.DoesNotContain("permission", claims);
    }

    [Theory]
    [InlineData("bad-signature")]
    [InlineData("expired")]
    [InlineData("not-yet-valid")]
    [InlineData("wrong-issuer")]
    [InlineData("wrong-audience")]
    [InlineData("wrong-algorithm")]
    [InlineData("missing-sub")]
    [InlineData("missing-email")]
    [InlineData("missing-iat")]
    public async Task InvalidAccessTokenReturns401(string invalidToken)
    {
        var signingKey = RandomNumberGenerator.GetBytes(32);
        await using var application = await CreateApplicationAsync(signingKey);
        using var client = application.GetTestClient();
        var token = CreateTokenForScenario(signingKey, invalidToken);
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", token);

        var response = await client.GetAsync("/test-business");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task OnlyLoginAndHealthEndpointsAllowAnonymousAccess()
    {
        await using var application = await CreateApplicationAsync(
            RandomNumberGenerator.GetBytes(32));
        var publicRoutes = application.Services
            .GetRequiredService<EndpointDataSource>()
            .Endpoints
            .Where(endpoint => endpoint.Metadata.GetMetadata<IAllowAnonymous>() is not null)
            .OfType<RouteEndpoint>()
            .Select(endpoint =>
            {
                var methods = endpoint.Metadata
                    .GetMetadata<HttpMethodMetadata>()?
                    .HttpMethods ?? [];
                return $"{string.Join(",", methods)} {endpoint.RoutePattern.RawText}"
                    .ToLowerInvariant();
            })
            .OrderBy(route => route, StringComparer.Ordinal)
            .ToArray();

        Assert.Equal(
            new[]
            {
                "get api/v1/health",
                "post api/v1/auth/login"
            },
            publicRoutes);
    }

    private static async Task<WebApplication> CreateApplicationAsync(byte[] signingKey)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            EnvironmentName = "Development"
        });
        builder.WebHost.UseTestServer();
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            [$"{JwtOptions.SectionName}:SigningKey"] = Convert.ToBase64String(signingKey)
        });
        builder.Services.AddControllers()
            .AddApplicationPart(typeof(AuthController).Assembly);
        builder.Services.AddSingleton<SqliteConnection>(_ =>
        {
            SqliteTestProvider.Initialize();
            var connection = new SqliteConnection("Data Source=:memory:");
            connection.Open();
            SqliteTestProvider.RegisterEmailCollation(connection);
            return connection;
        });
        builder.Services.AddDbContext<AppDbContext>((serviceProvider, options) =>
            options.UseSqlite(
                serviceProvider.GetRequiredService<SqliteConnection>()));
        builder.Services.AddSingleton<IAuthenticationService>(
            new StubAuthenticationService());
        builder.Services.AddExceptionHandler<ApiExceptionHandler>();
        builder.Services.AddProblemDetails();
        builder.Services.AddJwtTokenServices();
        builder.Services.AddJwtBearerAuthentication();

        var application = builder.Build();
        await using (var scope = application.Services.CreateAsyncScope())
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            await dbContext.Database.EnsureCreatedAsync();
        }

        application.UseExceptionHandler();
        application.UseAuthentication();
        application.UseAuthorization();
        application.MapControllers();
        application.MapGet("/test-business", (HttpContext context) =>
            Results.Json(new
            {
                claimTypes = context.User.Claims.Select(claim => claim.Type),
                subject = context.User.FindFirst(JwtRegisteredClaimNames.Sub)?.Value
            }));
        await application.StartAsync();
        return application;
    }

    private static string CreateTokenForScenario(byte[] signingKey, string scenario)
    {
        var now = DateTime.UtcNow;
        var tokenSigningKey = signingKey;
        var issuer = JwtOptions.Issuer;
        var audience = JwtOptions.Audience;
        var algorithm = SecurityAlgorithms.HmacSha256;
        var includeSubject = true;
        var includeEmail = true;
        var includeIssuedAt = true;
        DateTime? notBefore = null;
        DateTime? expires = null;
        DateTime? issuedAt = null;

        switch (scenario)
        {
            case "bad-signature":
                tokenSigningKey = RandomNumberGenerator.GetBytes(32);
                break;
            case "expired":
                issuedAt = now.AddHours(-1);
                expires = now.AddMinutes(-30);
                break;
            case "not-yet-valid":
                notBefore = now.AddHours(1);
                expires = now.AddHours(2);
                break;
            case "wrong-issuer":
                issuer = "NotBaoMart";
                break;
            case "wrong-audience":
                audience = "NotBaoMart.Web";
                break;
            case "wrong-algorithm":
                algorithm = SecurityAlgorithms.HmacSha384;
                tokenSigningKey = RandomNumberGenerator.GetBytes(48);
                break;
            case "missing-sub":
                includeSubject = false;
                break;
            case "missing-email":
                includeEmail = false;
                break;
            case "missing-iat":
                includeIssuedAt = false;
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(scenario), scenario, null);
        }

        return CreateToken(
            tokenSigningKey,
            issuer,
            audience,
            algorithm,
            includeSubject,
            includeEmail,
            includeIssuedAt,
            notBefore,
            expires,
            issuedAt);
    }

    private static string CreateToken(
        byte[] signingKey,
        string issuer,
        string audience,
        string algorithm,
        bool includeSubject,
        bool includeEmail,
        bool includeIssuedAt,
        DateTime? notBefore,
        DateTime? expires,
        DateTime? issuedAt)
    {
        var claims = new List<Claim>();
        if (includeSubject)
        {
            claims.Add(new Claim(
                JwtRegisteredClaimNames.Sub,
                Guid.NewGuid().ToString("D")));
        }

        if (includeEmail)
        {
            claims.Add(new Claim(
                JwtRegisteredClaimNames.Email,
                "cashier@example.com"));
        }

        if (includeIssuedAt)
        {
            var issuedAtSeconds = new DateTimeOffset(issuedAt ?? DateTime.UtcNow)
                .ToUnixTimeSeconds()
                .ToString(System.Globalization.CultureInfo.InvariantCulture);
            claims.Add(new Claim(
                JwtRegisteredClaimNames.Iat,
                issuedAtSeconds,
                ClaimValueTypes.Integer64));
        }

        var credentials = new SigningCredentials(
            new SymmetricSecurityKey(signingKey),
            algorithm);
        var token = new JwtSecurityToken(
            issuer,
            audience,
            claims,
            notBefore,
            expires ?? DateTime.UtcNow.AddMinutes(5),
            credentials);

        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    private sealed class StubAuthenticationService : IAuthenticationService
    {
        public Task<LoginResponseDto?> LoginAsync(
            string email,
            string password,
            CancellationToken cancellationToken = default)
        {
            return Task.FromResult<LoginResponseDto?>(new LoginResponseDto
            {
                AccessToken = "test-access-token",
                TokenType = "Bearer",
                ExpiresIn = JwtOptions.AccessTokenLifetimeSeconds,
                User = new AuthUserDto { Email = email }
            });
        }
        public Task<CurrentUserDto?> GetCurrentUserAsync(
            Guid userId,
            CancellationToken cancellationToken = default)
        {
            return Task.FromResult<CurrentUserDto?>(null);
        }
    }
}
