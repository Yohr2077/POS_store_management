using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using Backend.Authorization;
using Backend.Controllers;
using Backend.Data;
using Backend.DependencyInjection;
using Backend.ExceptionHandling;
using Backend.Models;
using Backend.Options;
using Backend.Repositories;
using Backend.Seed;
using Backend.Seed.Services;
using Backend.Seeding;
using Backend.Services;
using Backend.Tests.Helpers;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Backend.Tests.Controllers;

public sealed class AuthenticationEndToEndIntegrationTests
{
    private const string TestEmail = "cashier@example.com";
    private const string TestPassword = "Integration.Password123!@";
    private const string TestDatabase = "AuthIntegration";

    static AuthenticationEndToEndIntegrationTests()
    {
        SqliteTestProvider.Initialize();
    }

    [Fact]
    public async Task SeededAccountLogsInAndUsesJwtProtectedEndpoint()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        SqliteTestProvider.RegisterEmailCollation(connection);
        await using var application = await CreateApplicationAsync(connection);
        using var client = application.GetTestClient();

        var loginResponse = await client.PostAsJsonAsync(
            "/api/v1/auth/login",
            new
            {
                email = "  CASHIER@Example.COM ",
                password = TestPassword
            });

        Assert.Equal(HttpStatusCode.OK, loginResponse.StatusCode);
        using var loginJson = JsonDocument.Parse(
            await loginResponse.Content.ReadAsStringAsync());
        var loginBody = loginJson.RootElement;
        var accessToken = loginBody.GetProperty("accessToken").GetString()
            ?? throw new InvalidOperationException("Login response omitted accessToken.");
        Assert.Equal("Bearer", loginBody.GetProperty("tokenType").GetString());
        Assert.Equal(1800, loginBody.GetProperty("expiresIn").GetInt32());
        var userResponse = loginBody.GetProperty("user");
        Assert.Equal(TestEmail, userResponse.GetProperty("email").GetString());
        Assert.Equal("email", Assert.Single(userResponse.EnumerateObject()).Name);
        Assert.False(loginBody.TryGetProperty("refreshToken", out _));
        Assert.False(loginBody.TryGetProperty("passwordHash", out _));

        var adminPolicyRequest = new HttpRequestMessage(
            HttpMethod.Get,
            "/test-admin");
        adminPolicyRequest.Headers.Authorization =
            new AuthenticationHeaderValue("Bearer", accessToken);
        using var adminPolicyResponse = await client.SendAsync(adminPolicyRequest);
        Assert.Equal(HttpStatusCode.OK, adminPolicyResponse.StatusCode);

        var wrongEmailResponse = await client.PostAsJsonAsync(
            "/api/v1/auth/login",
            new { email = "unknown@example.com", password = TestPassword });
        var wrongPasswordResponse = await client.PostAsJsonAsync(
            "/api/v1/auth/login",
            new { email = TestEmail, password = TestPassword + "wrong" });
        Assert.Equal(HttpStatusCode.Unauthorized, wrongEmailResponse.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, wrongPasswordResponse.StatusCode);

        var authorizedRequest = new HttpRequestMessage(
            HttpMethod.Get,
            "/test-business");
        authorizedRequest.Headers.Authorization =
            new AuthenticationHeaderValue("Bearer", accessToken);
        using var authorizedResponse = await client.SendAsync(authorizedRequest);
        Assert.Equal(HttpStatusCode.OK, authorizedResponse.StatusCode);

        var unauthenticatedResponse = await client.GetAsync("/test-business");
        Assert.Equal(HttpStatusCode.Unauthorized, unauthenticatedResponse.StatusCode);

        using (var scope = application.Services.CreateScope())
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var user = await dbContext.Users.SingleAsync();
            Assert.Equal(TestEmail, user.Email);
            Assert.Equal(
                PasswordVerificationResult.Success,
                new PasswordHasher<User>().VerifyHashedPassword(
                    user,
                    user.PasswordHash,
                    TestPassword));

            user.IsActive = false;
            await dbContext.SaveChangesAsync();
        }

        var disabledLoginResponse = await client.PostAsJsonAsync(
            "/api/v1/auth/login",
            new { email = TestEmail, password = TestPassword });
        Assert.Equal(HttpStatusCode.Unauthorized, disabledLoginResponse.StatusCode);
        using var disabledLoginJson = JsonDocument.Parse(
            await disabledLoginResponse.Content.ReadAsStringAsync());
        Assert.Equal(
            "Invalid email or password.",
            disabledLoginJson.RootElement.GetProperty("title").GetString());

        var existingTokenRequest = new HttpRequestMessage(
            HttpMethod.Get,
            "/test-business");
        existingTokenRequest.Headers.Authorization =
            new AuthenticationHeaderValue("Bearer", accessToken);
        using var existingTokenResponse = await client.SendAsync(existingTokenRequest);
        Assert.Equal(HttpStatusCode.OK, existingTokenResponse.StatusCode);

        using var existingAdminPolicyRequest = new HttpRequestMessage(
            HttpMethod.Get,
            "/test-admin");
        existingAdminPolicyRequest.Headers.Authorization =
            new AuthenticationHeaderValue("Bearer", accessToken);
        using var existingAdminPolicyResponse =
            await client.SendAsync(existingAdminPolicyRequest);
        Assert.Equal(HttpStatusCode.OK, existingAdminPolicyResponse.StatusCode);
    }

    private static async Task<WebApplication> CreateApplicationAsync(
        SqliteConnection connection)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            EnvironmentName = "Development"
        });
        builder.WebHost.UseTestServer();
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            [$"{JwtOptions.SectionName}:SigningKey"] =
                Convert.ToBase64String(RandomNumberGenerator.GetBytes(32))
        });
        builder.Services.AddControllers()
            .AddApplicationPart(typeof(AuthController).Assembly);
        builder.Services.AddDbContext<AppDbContext>(
            options => options.UseSqlite(connection));
        builder.Services.AddScoped<IUserRepository, UserRepository>();
        builder.Services.AddScoped<IAuthenticationService, AuthenticationService>();
        builder.Services.AddScoped<IPasswordHasher<User>, PasswordHasher<User>>();
        builder.Services.AddScoped<IAccountSeedRepository, AccountSeedRepository>();
        builder.Services.AddScoped<IAccountSeedService, AccountSeedService>();
        builder.Services.AddExceptionHandler<ApiExceptionHandler>();
        builder.Services.AddProblemDetails();
        builder.Services.AddJwtTokenServices();
        builder.Services.AddJwtBearerAuthentication();

        var application = builder.Build();
        await SeedTestAccountAsync(application);

        application.UseExceptionHandler();
        application.UseAuthentication();
        application.UseAuthorization();
        application.MapControllers();
        application.MapGet("/test-business", (HttpContext context) =>
            Results.Ok(new
            {
                subject = context.User.FindFirst("sub")?.Value
            }));
        application.MapGet("/test-admin", () => Results.Ok())
            .RequireAuthorization(RoleAuthorizationPolicies.AdminOnly);
        await application.StartAsync();
        return application;
    }

    private static async Task SeedTestAccountAsync(WebApplication application)
    {
        await using var scope = application.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await dbContext.Database.EnsureCreatedAsync();
        dbContext.Roles.Add(new Role
        {
            RoleId = Guid.NewGuid(),
            RoleCode = "ADMIN",
            RoleName = "Admin",
            IsSystemRole = true,
            IsActive = true
        });
        await dbContext.SaveChangesAsync();
        var service = scope.ServiceProvider.GetRequiredService<IAccountSeedService>();
        var input = new StringReader(
            $"CREATE:{TestDatabase}{Environment.NewLine}{TestEmail}{Environment.NewLine}N{Environment.NewLine}");
        var output = new StringWriter();
        var error = new StringWriter();
        var passwordReads = 0;
        var command = new AccountSeedCommandRunner(
            service,
            input,
            output,
            error,
            () =>
            {
                passwordReads++;
                return TestPassword;
            });

        var exitCode = await command.RunAsync(
            "Development",
            "test-sqlite",
            TestDatabase);

        Assert.Equal(0, exitCode);
        Assert.Equal(2, passwordReads);
        Assert.DoesNotContain(TestPassword, output.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain(TestPassword, error.ToString(), StringComparison.Ordinal);
    }
}
