using System.ComponentModel.DataAnnotations;
using System.Reflection;
using Backend.Controllers;
using Backend.DTOs.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Routing;

namespace Backend.Tests.Controllers;

public sealed class AuthControllerTests
{
    [Fact]
    public void LoginEndpointUsesExactRouteAndAllowsAnonymousRequests()
    {
        var route = typeof(AuthController).GetCustomAttribute<RouteAttribute>();
        var action = typeof(AuthController).GetMethod(nameof(AuthController.Login))!;
        var httpPost = action.GetCustomAttribute<HttpPostAttribute>();

        Assert.Equal("api/v1/auth", route!.Template);
        Assert.Equal("login", httpPost!.Template);
        Assert.NotNull(action.GetCustomAttribute<AllowAnonymousAttribute>());
        // The controller exposes exactly two endpoints: anonymous login and authenticated /me.
        var endpoints = typeof(AuthController)
            .GetMethods(BindingFlags.Instance | BindingFlags.Public)
            .Where(method => method.GetCustomAttributes<HttpMethodAttribute>().Any())
            .Select(method => method.Name)
            .Order(StringComparer.Ordinal)
            .ToArray();
        Assert.Equal(new[] { nameof(AuthController.Login), nameof(AuthController.Me) }, endpoints);
    }
    [Fact]
    public void MeEndpointUsesExactRouteAndRequiresAuthentication()
    {
        var action = typeof(AuthController).GetMethod(nameof(AuthController.Me))!;
        var httpGet = action.GetCustomAttribute<HttpGetAttribute>();
        Assert.Equal("me", httpGet!.Template);
        Assert.NotNull(action.GetCustomAttribute<AuthorizeAttribute>());
        Assert.Null(action.GetCustomAttribute<AllowAnonymousAttribute>());
        Assert.Null(typeof(AuthController).GetCustomAttribute<AllowAnonymousAttribute>());
        // No client-supplied identifier: the only parameter is the cancellation token.
        Assert.Equal(
            new[] { typeof(CancellationToken) },
            action.GetParameters().Select(parameter => parameter.ParameterType).ToArray());
    }

    [Fact]
    public void LoginRequestRequiresEmailAndPasswordAndLimitsEmailTo254Characters()
    {
        var missingFields = new LoginRequestDto { Email = "", Password = "" };
        var missingValidationResults = Validate(missingFields);
        Assert.Contains(missingValidationResults, result =>
            result.MemberNames.Contains(nameof(LoginRequestDto.Email)));
        Assert.Contains(missingValidationResults, result =>
            result.MemberNames.Contains(nameof(LoginRequestDto.Password)));

        var tooLongEmail = new LoginRequestDto
        {
            Email = $"{new string('a', 243)}@example.com",
            Password = "password"
        };
        var longEmailResults = Validate(tooLongEmail);
        var lengthValidation = Assert.Single(longEmailResults, result =>
            result.MemberNames.Contains(nameof(LoginRequestDto.Email)));
        Assert.Contains("254", lengthValidation.ErrorMessage);
    }

    private static List<ValidationResult> Validate(LoginRequestDto request)
    {
        var validationResults = new List<ValidationResult>();
        Validator.TryValidateObject(
            request,
            new ValidationContext(request),
            validationResults,
            validateAllProperties: true);
        return validationResults;
    }

}
