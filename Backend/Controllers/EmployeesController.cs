using System.ComponentModel.DataAnnotations;
using Backend.Authorization;
using Backend.DTOs.Employees;
using Backend.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Backend.Controllers;

[ApiController]
[Route("api/v1/employees")]
[Authorize(Policy = RoleAuthorizationPolicies.ManageEmployees)]
public sealed class EmployeesController(IEmployeeManagementService employeeService)
    : ControllerBase
{
    [HttpGet]
    [EndpointSummary("List employee profiles")]
    [EndpointDescription("Returns a page of employee profiles without account secrets.")]
    [ProducesResponseType(typeof(EmployeePageResponse), StatusCodes.Status200OK)]
    public async Task<ActionResult<EmployeePageResponse>> GetPage(
        [FromQuery, Range(1, int.MaxValue)] int page = 1,
        [FromQuery, Range(1, 100)] int pageSize = 25,
        CancellationToken cancellationToken = default)
    {
        var response = await employeeService.GetPageAsync(
            page,
            pageSize,
            cancellationToken);
        return Ok(response);
    }

    [HttpGet("{id:guid}")]
    [EndpointSummary("Get an employee profile")]
    [ProducesResponseType(typeof(EmployeeResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<EmployeeResponse>> GetById(
        Guid id,
        CancellationToken cancellationToken)
    {
        var response = await employeeService.GetByIdAsync(id, cancellationToken);
        return response is null
            ? Problem(
                statusCode: StatusCodes.Status404NotFound,
                title: "Employee not found.")
            : Ok(response);
    }

    [HttpPost]
    [EndpointSummary("Create an employee profile (no login account)")]
    [ProducesResponseType(typeof(EmployeeResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<EmployeeResponse>> Create(
        [FromBody] CreateEmployeeRequest request,
        CancellationToken cancellationToken)
    {
        var result = await employeeService.CreateAsync(request, cancellationToken);
        if (result.Error != ManagementError.None)
        {
            return ToProblem(result.Error);
        }

        var response = result.Value!;
        return CreatedAtAction(
            nameof(GetById),
            new { id = response.EmployeeId },
            response);
    }

    [HttpPut("{id:guid}")]
    [EndpointSummary("Update an employee profile")]
    [ProducesResponseType(typeof(EmployeeResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<EmployeeResponse>> UpdateProfile(
        Guid id,
        [FromBody] UpdateEmployeeRequest request,
        CancellationToken cancellationToken)
    {
        var result = await employeeService.UpdateProfileAsync(
            id,
            request,
            cancellationToken);
        return result.Error == ManagementError.None
            ? Ok(result.Value)
            : ToProblem(result.Error);
    }

    [HttpPatch("{id:guid}/status")]
    [EndpointSummary("Enable or disable an employee profile (the login account is not changed)")]
    [ProducesResponseType(typeof(EmployeeResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<EmployeeResponse>> SetActive(
        Guid id,
        [FromBody] UpdateEmployeeStatusRequest request,
        CancellationToken cancellationToken)
    {
        var result = await employeeService.SetActiveAsync(
            id,
            request.IsActive,
            cancellationToken);
        return result.Error == ManagementError.None
            ? Ok(result.Value)
            : ToProblem(result.Error);
    }

    private ObjectResult ToProblem(ManagementError error)
    {
        return error switch
        {
            ManagementError.NotFound => Problem(
                statusCode: StatusCodes.Status404NotFound,
                title: "Employee not found."),
            ManagementError.InvalidEmail => Problem(
                statusCode: StatusCodes.Status400BadRequest,
                title: "Email is invalid."),
            ManagementError.InvalidPassword => Problem(
                statusCode: StatusCodes.Status400BadRequest,
                title: "Password does not meet the approved policy."),
            ManagementError.InvalidRole => Problem(
                statusCode: StatusCodes.Status400BadRequest,
                title: "RoleCode must identify an active system role."),
            ManagementError.InvalidRequest => Problem(
                statusCode: StatusCodes.Status400BadRequest,
                title: "Employee profile fields are invalid."),
            ManagementError.Conflict => Problem(
                statusCode: StatusCodes.Status409Conflict,
                title: "Email is already in use."),
            ManagementError.LastActiveAdmin => Problem(
                statusCode: StatusCodes.Status409Conflict,
                title: "The last active ADMIN cannot be disabled or demoted."),
            ManagementError.AdminLockUnavailable => Problem(
                statusCode: StatusCodes.Status503ServiceUnavailable,
                title: "Could not safely serialize the ADMIN account change."),
            _ => Problem(
                statusCode: StatusCodes.Status500InternalServerError,
                title: "An unexpected management error occurred.")
        };
    }
}
