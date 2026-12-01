using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Backend.Controllers;
using Backend.DTOs.Auth;
using Backend.ExceptionHandling;
using Backend.Services;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace Backend.Tests.Controllers;

public sealed class AuthApiIntegrationTests
{
    [Fact]
    public async Task PostLoginReturnsDirectResponseWithoutAuthenticationHeader()
    {
        var loginResponse = new LoginResponseDto
        {
            AccessToken = "test-access-token",
            TokenType = "Bearer",
            ExpiresIn = 1800,
            User = new AuthUserDto { Email = "cashier@example.com" }
        };
        var authenticationService = new StubAuthenticationService(loginResponse);
        await using var application = await CreateApplicationAsync(authenticationService);
        using var client = application.GetTestClient();

        var response = await client.PostAsJsonAsync(
            "/api/v1/auth/login",
            new { email = "cashier@example.com", password = "test-password" });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(1, authenticationService.CallCount);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var root = json.RootElement;
        Assert.Equal("test-access-token", root.GetProperty("accessToken").GetString());
        Assert.Equal("Bearer", root.GetProperty("tokenType").GetString());
        Assert.Equal(1800, root.GetProperty("expiresIn").GetInt32());
        var user = root.GetProperty("user");
        Assert.Equal("cashier@example.com", user.GetProperty("email").GetString());
        Assert.Equal("email", Assert.Single(user.EnumerateObject()).Name);
        Assert.False(root.TryGetProperty("refreshToken", out _));
        Assert.False(root.TryGetProperty("passwordHash", out _));
        Assert.False(root.TryGetProperty("userId", out _));
    }

    [Fact]
    public async Task InvalidRequestReturns400WithoutCallingAuthenticationService()
    {
        var authenticationService = new StubAuthenticationService(null);
        await using var application = await CreateApplicationAsync(authenticationService);
        using var client = application.GetTestClient();

        var response = await client.PostAsJsonAsync(
            "/api/v1/auth/login",
            new { email = "cashier@example.com", password = "" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(0, authenticationService.CallCount);

        var overlengthEmailResponse = await client.PostAsJsonAsync(
            "/api/v1/auth/login",
            new
            {
                email = $"{new string('a', 243)}@example.com",
                password = "test-password"
            });

        Assert.Equal(HttpStatusCode.BadRequest, overlengthEmailResponse.StatusCode);
        Assert.Equal(0, authenticationService.CallCount);
    }

    [Fact]
    public async Task InvalidCredentialsReturnGeneric401()
    {
        var authenticationService = new StubAuthenticationService(null);
        await using var application = await CreateApplicationAsync(authenticationService);
        using var client = application.GetTestClient();

        var response = await client.PostAsJsonAsync(
            "/api/v1/auth/login",
            new { email = "cashier@example.com", password = "wrong-password" });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal(
            "Invalid email or password.",
            json.RootElement.GetProperty("title").GetString());
    }

    [Fact]
    public async Task LoginRouteDoesNotAcceptGet()
    {
        await using var application = await CreateApplicationAsync(
            new StubAuthenticationService(null));
        using var client = application.GetTestClient();

        var response = await client.GetAsync("/api/v1/auth/login");

        Assert.Equal(HttpStatusCode.MethodNotAllowed, response.StatusCode);
    }

    [Fact]
    public async Task UnexpectedFailureReturnsGeneric500WithoutInternalDetails()
    {
        const string internalDetails = "password=<test>; hash=<test>; access-token=<test>";
        var authenticationService = new StubAuthenticationService(
            null,
            new InvalidOperationException(internalDetails));
        await using var application = await CreateApplicationAsync(authenticationService);
        using var client = application.GetTestClient();

        var response = await client.PostAsJsonAsync(
            "/api/v1/auth/login",
            new { email = "cashier@example.com", password = "test-password" });

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        var responseText = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain(internalDetails, responseText);
        using var json = JsonDocument.Parse(responseText);
        Assert.Equal(
            "An unexpected error occurred.",
            json.RootElement.GetProperty("title").GetString());
    }

    private static async Task<WebApplication> CreateApplicationAsync(
        IAuthenticationService authenticationService)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            EnvironmentName = "Development"
        });
        builder.WebHost.UseTestServer();
        builder.Services.AddControllers()
            .AddApplicationPart(typeof(AuthController).Assembly);
        builder.Services.AddSingleton(authenticationService);
        builder.Services.AddExceptionHandler<ApiExceptionHandler>();
        builder.Services.AddProblemDetails();

        var application = builder.Build();
        application.UseExceptionHandler();
        application.MapControllers();
        await application.StartAsync();
        return application;
    }

    private sealed class StubAuthenticationService(
        LoginResponseDto? response,
        Exception? exception = null) : IAuthenticationService
    {
        public int CallCount { get; private set; }

        public Task<LoginResponseDto?> LoginAsync(
            string email,
            string password,
            CancellationToken cancellationToken = default)
        {
            CallCount++;
            if (exception is not null)
            {
                return Task.FromException<LoginResponseDto?>(exception);
            }

            return Task.FromResult(response);
        }
        public Task<CurrentUserDto?> GetCurrentUserAsync(
            Guid userId,
            CancellationToken cancellationToken = default)
        {
            return Task.FromResult<CurrentUserDto?>(null);
        }
    }
}
