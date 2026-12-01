using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Backend.Authorization;
using Backend.DTOs.Accounts;
using Backend.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Backend.Controllers;

[ApiController]
[Route("api/v1/accounts")]
[Authorize(Policy = RoleAuthorizationPolicies.ManageAccounts)]
public sealed class AccountsController(IAccountManagementService accountService)
    : ControllerBase
{
    [HttpGet]
    [EndpointSummary("List login accounts")]
    [EndpointDescription("Returns a page of accounts with their linked employee name; no credentials.")]
    [ProducesResponseType(typeof(AccountPageResponse), StatusCodes.Status200OK)]
    public async Task<ActionResult<AccountPageResponse>> GetPage(
        [FromQuery, Range(1, int.MaxValue)] int page = 1,
        [FromQuery, Range(1, 100)] int pageSize = 25,
        CancellationToken cancellationToken = default)
    {
        var response = await accountService.GetPageAsync(page, pageSize, cancellationToken);
        return Ok(response);
    }

    [HttpGet("available-employees")]
    [EndpointSummary("List employees that can receive a login account")]
    [EndpointDescription("Active employees without a login account, for choosing the employee of a new account. Returns only EmployeeId, FullName and PhoneNumber; account creation re-validates the employee.")]
    [ProducesResponseType(typeof(AvailableEmployeePageResponse), StatusCodes.Status200OK)]
    public async Task<ActionResult<AvailableEmployeePageResponse>> GetAvailableEmployees(
        [FromQuery, Range(1, int.MaxValue)] int page = 1,
        [FromQuery, Range(1, 100)] int pageSize = 100,
        CancellationToken cancellationToken = default)
    {
        var response = await accountService.GetAvailableEmployeesPageAsync(
            page,
            pageSize,
            cancellationToken);
        return Ok(response);
    }

    [HttpPost]
    [EndpointSummary("Create a login account for an existing employee")]
    [EndpointDescription("The employee must exist, be active and have no account yet.")]
    [ProducesResponseType(typeof(AccountResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<AccountResponse>> Create(
        [FromBody] CreateAccountRequest request,
        CancellationToken cancellationToken)
    {
        var result = await accountService.CreateAsync(request, cancellationToken);
        if (result.Error != ManagementError.None)
        {
            return ToProblem(result.Error);
        }

        var response = result.Value!;
        return CreatedAtAction(nameof(GetById), new { userId = response.UserId }, response);
    }
    [HttpGet("{userId:guid}")]
    [EndpointSummary("Get account details")]
    [EndpointDescription("Returns non-sensitive account and linked employee details.")]
    [ProducesResponseType(typeof(AccountResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<AccountResponse>> GetById(
        Guid userId,
        CancellationToken cancellationToken)
    {
        var response = await accountService.GetByIdAsync(userId, cancellationToken);
        return response is null
            ? Problem(
                statusCode: StatusCodes.Status404NotFound,
                title: "Account not found.")
            : Ok(response);
    }

    [HttpPut("{userId:guid}/email")]
    [EndpointSummary("Change an account's login email")]
    [ProducesResponseType(typeof(AccountResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<AccountResponse>> UpdateEmail(
        Guid userId,
        [FromBody] UpdateAccountEmailRequest request,
        CancellationToken cancellationToken)
    {
        var result = await accountService.UpdateEmailAsync(
            userId,
            request.Email,
            cancellationToken);
        return result.Error == ManagementError.None
            ? Ok(result.Value)
            : ToProblem(result.Error);
    }

    [HttpPut("{userId:guid}/role")]
    [EndpointSummary("Change an account's system role")]
    [ProducesResponseType(typeof(AccountResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<AccountResponse>> UpdateRole(
        Guid userId,
        [FromBody] UpdateAccountRoleRequest request,
        CancellationToken cancellationToken)
    {
        var result = await accountService.UpdateRoleAsync(
            userId,
            request.RoleCode,
            cancellationToken);
        return result.Error == ManagementError.None
            ? Ok(result.Value)
            : ToProblem(result.Error);
    }

    [HttpPatch("{userId:guid}/status")]
    [EndpointSummary("Enable or disable an account and its employee")]
    [ProducesResponseType(typeof(AccountResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<AccountResponse>> SetActive(
        Guid userId,
        [FromBody] UpdateAccountStatusRequest request,
        CancellationToken cancellationToken)
    {
        var result = await accountService.SetActiveAsync(
            userId,
            request.IsActive,
            cancellationToken);
        return result.Error == ManagementError.None
            ? Ok(result.Value)
            : ToProblem(result.Error);
    }

    [HttpPost("{userId:guid}/password-reset")]
    [EndpointSummary("Reset another employee's password")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> ResetPassword(
        Guid userId,
        [FromBody] ResetAccountPasswordRequest request,
        CancellationToken cancellationToken)
    {
        var actorClaim = User.FindFirstValue("sub")
            ?? User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!Guid.TryParse(actorClaim, out var actorUserId))
        {
            return Problem(
                statusCode: StatusCodes.Status401Unauthorized,
                title: "The authenticated account identifier is invalid.");
        }

        var result = await accountService.ResetPasswordAsync(
            userId,
            actorUserId,
            request.Password,
            cancellationToken);
        return result.Error == ManagementError.None
            ? NoContent()
            : ToProblem(result.Error);
    }

    private ObjectResult ToProblem(ManagementError error)
    {
        return error switch
        {
            ManagementError.NotFound => Problem(
                statusCode: StatusCodes.Status404NotFound,
                title: "Account not found."),
            ManagementError.InvalidEmail => Problem(
                statusCode: StatusCodes.Status400BadRequest,
                title: "Email is invalid."),
            ManagementError.InvalidPassword => Problem(
                statusCode: StatusCodes.Status400BadRequest,
                title: "Password does not meet the approved policy."),
            ManagementError.InvalidRole => Problem(
                statusCode: StatusCodes.Status400BadRequest,
                title: "RoleCode must identify an active system role."),
            ManagementError.SelfPasswordReset => Problem(
                statusCode: StatusCodes.Status400BadRequest,
                title: "Use a future self-service password change flow for your own account."),
            ManagementError.Conflict => Problem(
                statusCode: StatusCodes.Status409Conflict,
                title: "Email is already in use."),
            ManagementError.LastActiveAdmin => Problem(
                statusCode: StatusCodes.Status409Conflict,
                title: "The last active ADMIN cannot be disabled or demoted."),
            ManagementError.InvalidRequest => Problem(
                statusCode: StatusCodes.Status400BadRequest,
                title: "EmployeeId must identify an employee."),
            ManagementError.EmployeeNotFound => Problem(
                statusCode: StatusCodes.Status404NotFound,
                title: "Employee not found."),
            ManagementError.EmployeeInactive => Problem(
                statusCode: StatusCodes.Status409Conflict,
                title: "The employee is inactive."),
            ManagementError.EmployeeAlreadyHasAccount => Problem(
                statusCode: StatusCodes.Status409Conflict,
                title: "The employee already has an account."),
            ManagementError.AdminLockUnavailable => Problem(
                statusCode: StatusCodes.Status503ServiceUnavailable,
                title: "Could not safely serialize the ADMIN account change."),
            _ => Problem(
                statusCode: StatusCodes.Status500InternalServerError,
                title: "An unexpected management error occurred.")
        };
    }
}
