using System.IdentityModel.Tokens.Jwt;
using Backend.DTOs.Auth;
using Backend.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Backend.Controllers;

[ApiController]
[Route("api/v1/auth")]
public sealed class AuthController(IAuthenticationService authenticationService)
    : ControllerBase
{
    [HttpPost("login")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(LoginResponseDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<LoginResponseDto>> Login(
        [FromBody] LoginRequestDto request,
        CancellationToken cancellationToken)
    {
        var response = await authenticationService.LoginAsync(
            request.Email,
            request.Password,
            cancellationToken);

        if (response is null)
        {
            return Unauthorized(new ProblemDetails
            {
                Status = StatusCodes.Status401Unauthorized,
                Title = "Invalid email or password."
            });
        }

        return Ok(response);
    }

    /// <summary>
    /// Returns the signed-in account's email and current role. The user is identified only by the
    /// JWT 'sub' claim (no client-supplied ID); email and role are read from the database.
    /// </summary>
    [HttpGet("me")]
    [Authorize]
    [ProducesResponseType(typeof(CurrentUserDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<CurrentUserDto>> Me(CancellationToken cancellationToken)
    {
        var subjectClaims = User.FindAll(JwtRegisteredClaimNames.Sub).ToArray();
        if (subjectClaims.Length != 1
            || !Guid.TryParseExact(subjectClaims[0].Value, "D", out var userId)
            || userId == Guid.Empty)
        {
            return CurrentUserUnavailable();
        }

        var currentUser = await authenticationService.GetCurrentUserAsync(
            userId,
            cancellationToken);

        return currentUser is null ? CurrentUserUnavailable() : Ok(currentUser);
    }

    private UnauthorizedObjectResult CurrentUserUnavailable()
    {
        return Unauthorized(new ProblemDetails
        {
            Status = StatusCodes.Status401Unauthorized,
            Title = "The authenticated account is not available."
        });
    }
}
