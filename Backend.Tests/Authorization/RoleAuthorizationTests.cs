using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Claims;
using System.Security.Cryptography;
using Backend.Authorization;
using Backend.Data;
using Backend.DependencyInjection;
using Backend.Models;
using Backend.Options;
using Backend.Services;
using Backend.Tests.Helpers;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Infrastructure;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Backend.Tests.Authorization;

public sealed class RoleAuthorizationTests
{
    [Theory]
    [InlineData(RoleAuthorizationPolicies.AdminRole, HttpStatusCode.OK)]
    [InlineData(RoleAuthorizationPolicies.ManagerRole, HttpStatusCode.Forbidden)]
    [InlineData(RoleAuthorizationPolicies.CashierRole, HttpStatusCode.Forbidden)]
    [InlineData(RoleAuthorizationPolicies.WarehouseStaffRole, HttpStatusCode.Forbidden)]
    public async Task AdminOnlyAllowsOnlyAdminSystemRole(
        string roleCode,
        HttpStatusCode expectedStatus)
    {
        await using var connection = await OpenConnectionAsync();
        await using var application = await CreateApplicationAsync(
            connection,
            userRoleCode: roleCode);
        using var client = application.GetTestClient();
        var userId = await GetUserIdAsync(application);
        var token = CreateAccessToken(application, userId);

        using var response = await SendAuthorizedAsync(client, "/test-admin", token);

        Assert.Equal(expectedStatus, response.StatusCode);
    }

    [Fact]
    public async Task MissingRoleIsDenied()
    {
        await using var connection = await OpenConnectionAsync();
        await using var application = await CreateApplicationAsync(
            connection,
            roleExists: false);
        using var client = application.GetTestClient();
        var userId = await GetUserIdAsync(application);
        var token = CreateAccessToken(application, userId);

        using var response = await SendAuthorizedAsync(client, "/test-admin", token);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task InactiveRoleIsDenied()
    {
        await using var connection = await OpenConnectionAsync();
        await using var application = await CreateApplicationAsync(
            connection,
            userRoleIsActive: false);
        using var client = application.GetTestClient();
        var userId = await GetUserIdAsync(application);
        var token = CreateAccessToken(application, userId);

        using var response = await SendAuthorizedAsync(client, "/test-admin", token);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task NonSystemRoleIsDenied()
    {
        await using var connection = await OpenConnectionAsync();
        await using var application = await CreateApplicationAsync(
            connection,
            userRoleIsSystemRole: false);
        using var client = application.GetTestClient();
        var userId = await GetUserIdAsync(application);
        var token = CreateAccessToken(application, userId);

        using var response = await SendAuthorizedAsync(client, "/test-admin", token);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task MissingOrInvalidSubjectIsDeniedByHandler()
    {
        await using var connection = await OpenConnectionAsync();
        await using var application = await CreateApplicationAsync(connection);
        using var scope = application.Services.CreateScope();
        var authorization = scope.ServiceProvider
            .GetRequiredService<IAuthorizationService>();
        var requirement = new RoleRequirement(RoleAuthorizationPolicies.AdminRole);
        var missingSubject = new ClaimsPrincipal(new ClaimsIdentity(
            [new Claim(JwtRegisteredClaimNames.Email, "admin@example.com")],
            authenticationType: "test"));
        var invalidSubject = new ClaimsPrincipal(new ClaimsIdentity(
            [new Claim(JwtRegisteredClaimNames.Sub, "not-a-guid")],
            authenticationType: "test"));

        var missingResult = await authorization.AuthorizeAsync(
            missingSubject,
            resource: null,
            requirement);
        var invalidResult = await authorization.AuthorizeAsync(
            invalidSubject,
            resource: null,
            requirement);

        Assert.False(missingResult.Succeeded);
        Assert.False(invalidResult.Succeeded);
    }

    [Fact]
    public async Task UserWithoutDatabaseRecordIsDenied()
    {
        await using var connection = await OpenConnectionAsync();
        await using var application = await CreateApplicationAsync(connection);
        using var client = application.GetTestClient();
        var token = CreateAccessToken(application, Guid.NewGuid());

        using var response = await SendAuthorizedAsync(client, "/test-admin", token);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task RoleChangeTakesEffectOnNextRequestWithoutReissuingToken()
    {
        await using var connection = await OpenConnectionAsync();
        await using var application = await CreateApplicationAsync(connection);
        using var client = application.GetTestClient();
        var userId = await GetUserIdAsync(application);
        var token = CreateAccessToken(application, userId);

        using var initialResponse = await SendAuthorizedAsync(
            client,
            "/test-admin",
            token);
        Assert.Equal(HttpStatusCode.OK, initialResponse.StatusCode);

        await using (var scope = application.Services.CreateAsyncScope())
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var user = await dbContext.Users.SingleAsync();
            var cashierRole = await dbContext.Roles.SingleAsync(
                role => role.RoleCode == RoleAuthorizationPolicies.CashierRole);
            user.RoleId = cashierRole.RoleId;
            await dbContext.SaveChangesAsync();
        }

        using var nextResponse = await SendAuthorizedAsync(
            client,
            "/test-admin",
            token);
        Assert.Equal(HttpStatusCode.Forbidden, nextResponse.StatusCode);
    }

    [Fact]
    public async Task InactiveUserWithValidTokenIsNotRejectedByRoleHandler()
    {
        await using var connection = await OpenConnectionAsync();
        await using var application = await CreateApplicationAsync(
            connection,
            userIsActive: false);
        using var client = application.GetTestClient();
        var userId = await GetUserIdAsync(application);
        var token = CreateAccessToken(application, userId);

        using var response = await SendAuthorizedAsync(client, "/test-admin", token);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task AuthorizationPoliciesMatchApprovedRoleMatrix()
    {
        await using var connection = await OpenConnectionAsync();
        await using var application = await CreateApplicationAsync(connection);
        using var scope = application.Services.CreateScope();
        var policyProvider = scope.ServiceProvider
            .GetRequiredService<IAuthorizationPolicyProvider>();
        // Task 8.5.13: ADMIN manages accounts only; MANAGER manages employee profiles; ADMIN is in
        // no business policy; MANAGER, CASHIER and WAREHOUSE_STAFF keep their previous rights.
        var expectedPolicies = new Dictionary<string, string[]>(StringComparer.Ordinal)
        {
            [RoleAuthorizationPolicies.AdminOnly] =
                [RoleAuthorizationPolicies.AdminRole],
            [RoleAuthorizationPolicies.ManageAccounts] =
                [RoleAuthorizationPolicies.AdminRole],
            [RoleAuthorizationPolicies.ManageEmployees] =
                [RoleAuthorizationPolicies.ManagerRole],
            [RoleAuthorizationPolicies.ViewProducts] =
                [RoleAuthorizationPolicies.ManagerRole, RoleAuthorizationPolicies.CashierRole,
                    RoleAuthorizationPolicies.WarehouseStaffRole],
            [RoleAuthorizationPolicies.ManageProducts] =
                [RoleAuthorizationPolicies.ManagerRole],
            [RoleAuthorizationPolicies.ManagePurchasing] =
                [RoleAuthorizationPolicies.ManagerRole, RoleAuthorizationPolicies.WarehouseStaffRole],
            [RoleAuthorizationPolicies.ConfirmReceiving] =
                [RoleAuthorizationPolicies.ManagerRole],
            [RoleAuthorizationPolicies.ManageInventoryDraft] =
                [RoleAuthorizationPolicies.ManagerRole, RoleAuthorizationPolicies.WarehouseStaffRole],
            [RoleAuthorizationPolicies.ApproveInventoryAdjustment] =
                [RoleAuthorizationPolicies.ManagerRole],
            [RoleAuthorizationPolicies.AccessPos] =
                [RoleAuthorizationPolicies.ManagerRole, RoleAuthorizationPolicies.CashierRole],
            [RoleAuthorizationPolicies.ApproveReturn] =
                [RoleAuthorizationPolicies.ManagerRole],
            [RoleAuthorizationPolicies.ExecuteRefund] =
                [RoleAuthorizationPolicies.ManagerRole],
            [RoleAuthorizationPolicies.ManagePromotions] =
                [RoleAuthorizationPolicies.ManagerRole],
            [RoleAuthorizationPolicies.ViewFinancialReports] =
                [RoleAuthorizationPolicies.ManagerRole],
            [RoleAuthorizationPolicies.ViewInventoryReports] =
                [RoleAuthorizationPolicies.ManagerRole, RoleAuthorizationPolicies.WarehouseStaffRole]
        };

        // Every policy constant on RoleAuthorizationPolicies is covered, and ADMIN appears only in
        // the account policies.
        var declaredPolicies = typeof(RoleAuthorizationPolicies)
            .GetFields(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static)
            .Where(field => field.IsLiteral && !field.Name.EndsWith("Role", StringComparison.Ordinal))
            .Select(field => (string)field.GetRawConstantValue()!)
            .ToArray();
        Assert.Equal(
            declaredPolicies.OrderBy(name => name, StringComparer.Ordinal),
            expectedPolicies.Keys.OrderBy(name => name, StringComparer.Ordinal));
        Assert.All(
            expectedPolicies.Where(entry => entry.Key is not (RoleAuthorizationPolicies.AdminOnly
                or RoleAuthorizationPolicies.ManageAccounts)),
            entry => Assert.DoesNotContain(RoleAuthorizationPolicies.AdminRole, entry.Value));

        foreach (var expected in expectedPolicies)
        {
            var policy = await policyProvider.GetPolicyAsync(expected.Key);
            Assert.NotNull(policy);
            var requirement = Assert.Single(
                policy.Requirements.OfType<RoleRequirement>());

            Assert.Equal(
                expected.Value.OrderBy(role => role, StringComparer.Ordinal),
                requirement.AllowedRoleCodes.OrderBy(role => role, StringComparer.Ordinal));
            Assert.Contains(
                policy.Requirements,
                item => item is DenyAnonymousAuthorizationRequirement);
        }

        var fallbackPolicy = await policyProvider.GetFallbackPolicyAsync();
        Assert.NotNull(fallbackPolicy);
        Assert.Contains(
            fallbackPolicy.Requirements,
            item => item is DenyAnonymousAuthorizationRequirement);
    }

    [Fact]
    public async Task UnauthenticatedRequestGets401AndInsufficientRoleGets403()
    {
        await using var connection = await OpenConnectionAsync();
        await using var application = await CreateApplicationAsync(
            connection,
            userRoleCode: RoleAuthorizationPolicies.CashierRole);
        using var client = application.GetTestClient();
        using var unauthenticatedResponse = await client.GetAsync("/test-admin");
        var userId = await GetUserIdAsync(application);
        var token = CreateAccessToken(application, userId);
        using var insufficientRoleResponse = await SendAuthorizedAsync(
            client,
            "/test-admin",
            token);
        using var fallbackResponse = await client.GetAsync("/test-fallback");

        Assert.Equal(HttpStatusCode.Unauthorized, unauthenticatedResponse.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, insufficientRoleResponse.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, fallbackResponse.StatusCode);

        using var authorizedFallbackResponse = await SendAuthorizedAsync(
            client,
            "/test-fallback",
            token);
        Assert.Equal(HttpStatusCode.OK, authorizedFallbackResponse.StatusCode);
    }

    private static async Task<SqliteConnection> OpenConnectionAsync()
    {
        SqliteTestProvider.Initialize();
        var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        SqliteTestProvider.RegisterEmailCollation(connection);
        return connection;
    }

    private static async Task<WebApplication> CreateApplicationAsync(
        SqliteConnection connection,
        string userRoleCode = RoleAuthorizationPolicies.AdminRole,
        bool userRoleIsActive = true,
        bool userRoleIsSystemRole = true,
        bool roleExists = true,
        bool userIsActive = true)
    {
        var signingKey = RandomNumberGenerator.GetBytes(32);
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            EnvironmentName = "Development"
        });
        builder.WebHost.UseTestServer();
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            [$"{JwtOptions.SectionName}:SigningKey"] =
                Convert.ToBase64String(signingKey)
        });
        builder.Services.AddDbContext<AppDbContext>(
            options => options.UseSqlite(connection));
        builder.Services.AddJwtTokenServices();
        builder.Services.AddJwtBearerAuthentication();

        var application = builder.Build();
        await SeedTestDataAsync(
            application,
            userRoleCode,
            userRoleIsActive,
            userRoleIsSystemRole,
            roleExists,
            userIsActive);
        application.UseAuthentication();
        application.UseAuthorization();
        application.MapGet("/test-admin", () => Results.Ok())
            .RequireAuthorization(RoleAuthorizationPolicies.AdminOnly);
        application.MapGet("/test-fallback", () => Results.Ok());
        await application.StartAsync();
        return application;
    }

    private static async Task SeedTestDataAsync(
        WebApplication application,
        string userRoleCode,
        bool userRoleIsActive,
        bool userRoleIsSystemRole,
        bool roleExists,
        bool userIsActive)
    {
        await using var scope = application.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await dbContext.Database.EnsureCreatedAsync();

        var roles = new[]
        {
            CreateRole(RoleAuthorizationPolicies.AdminRole),
            CreateRole(RoleAuthorizationPolicies.ManagerRole),
            CreateRole(RoleAuthorizationPolicies.CashierRole),
            CreateRole(RoleAuthorizationPolicies.WarehouseStaffRole)
        }.Where(role => roleExists || role.RoleCode != userRoleCode)
            .ToArray();

        var assignedRole = roles.SingleOrDefault(
            role => role.RoleCode == userRoleCode);
        if (assignedRole is not null)
        {
            assignedRole.IsActive = userRoleIsActive;
            assignedRole.IsSystemRole = userRoleIsSystemRole;
        }

        dbContext.Roles.AddRange(roles);
        await dbContext.SaveChangesAsync();

        var employee = new Employee { EmployeeId = Guid.NewGuid() };
        var user = new User
        {
            UserId = Guid.NewGuid(),
            EmployeeId = employee.EmployeeId,
            RoleId = assignedRole?.RoleId ?? Guid.NewGuid(),
            Email = "authorization@example.com",
            PasswordHash = "test-only-hash",
            IsActive = userIsActive
        };
        dbContext.Employees.Add(employee);
        await dbContext.SaveChangesAsync();

        if (!roleExists)
        {
            await dbContext.Database.ExecuteSqlRawAsync("PRAGMA foreign_keys = OFF;");
        }

        try
        {
            dbContext.Users.Add(user);
            await dbContext.SaveChangesAsync();
        }
        finally
        {
            if (!roleExists)
            {
                await dbContext.Database.ExecuteSqlRawAsync("PRAGMA foreign_keys = ON;");
            }
        }
    }

    private static Role CreateRole(string roleCode)
    {
        var roleName = roleCode switch
        {
            RoleAuthorizationPolicies.AdminRole => "Admin",
            RoleAuthorizationPolicies.ManagerRole => "Manager",
            RoleAuthorizationPolicies.CashierRole => "Cashier",
            RoleAuthorizationPolicies.WarehouseStaffRole => "Warehouse Staff",
            _ => throw new ArgumentOutOfRangeException(nameof(roleCode), roleCode, null)
        };

        return new Role
        {
            RoleId = Guid.NewGuid(),
            RoleCode = roleCode,
            RoleName = roleName,
            IsSystemRole = true,
            IsActive = true
        };
    }

    private static async Task<Guid> GetUserIdAsync(WebApplication application)
    {
        await using var scope = application.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await dbContext.Users
            .Select(user => user.UserId)
            .SingleAsync();
    }

    private static string CreateAccessToken(WebApplication application, Guid userId)
    {
        var tokenService = application.Services
            .GetRequiredService<IAccessTokenService>();
        return tokenService.CreateAccessToken(new User
        {
            UserId = userId,
            Email = "authorization@example.com",
            PasswordHash = "test-only-hash",
            IsActive = true
        }).AccessToken;
    }

    private static async Task<HttpResponseMessage> SendAuthorizedAsync(
        HttpClient client,
        string path,
        string token)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, path);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return await client.SendAsync(request);
    }
}
