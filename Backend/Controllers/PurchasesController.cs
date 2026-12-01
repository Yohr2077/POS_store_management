using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Backend.Authorization;
using Backend.DTOs.Common;
using Backend.DTOs.Purchases;
using Backend.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Backend.Controllers;

[ApiController]
[Route("api/v1/purchases")]
[Authorize(Policy = RoleAuthorizationPolicies.ManagePurchasing)]
public sealed class PurchasesController(IPurchasingService purchasingService) : ControllerBase
{
    [HttpGet]
    [EndpointSummary("List purchase orders")]
    [ProducesResponseType(typeof(PageResponse<PurchaseListItemResponse>), StatusCodes.Status200OK)]
    public async Task<ActionResult<PageResponse<PurchaseListItemResponse>>> GetPage(
        [FromQuery, Range(1, int.MaxValue)] int page = 1,
        [FromQuery, Range(1, 100)] int pageSize = 20,
        [FromQuery, StringLength(100)] string? search = null,
        [FromQuery, StringLength(20)] string? status = null,
        CancellationToken cancellationToken = default)
    {
        return Ok(await purchasingService.GetPurchasesPageAsync(
            page,
            pageSize,
            search,
            status,
            cancellationToken));
    }

    [HttpGet("{id:guid}")]
    [EndpointSummary("Get a purchase order")]
    [ProducesResponseType(typeof(PurchaseResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PurchaseResponse>> GetById(
        Guid id,
        CancellationToken cancellationToken)
    {
        var response = await purchasingService.GetPurchaseByIdAsync(id, cancellationToken);
        return response is null
            ? Problem(
                statusCode: StatusCodes.Status404NotFound,
                title: "Purchase order not found.")
            : Ok(response);
    }

    [HttpPost]
    [EndpointSummary("Create a draft purchase order")]
    [ProducesResponseType(typeof(PurchaseResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<PurchaseResponse>> Create(
        [FromBody] CreatePurchaseRequest request,
        CancellationToken cancellationToken)
    {
        if (!TryGetActorUserId(out var actorUserId))
        {
            return InvalidActorProblem();
        }

        var result = await purchasingService.CreatePurchaseAsync(
            request,
            actorUserId,
            cancellationToken);
        if (result.Error != PurchasingError.None)
        {
            return ToProblem(result.Error);
        }

        var response = result.Value!;
        return CreatedAtAction(nameof(GetById), new { id = response.PurchaseId }, response);
    }

    [HttpPut("{id:guid}")]
    [EndpointSummary("Replace the details of a draft purchase")]
    [ProducesResponseType(typeof(PurchaseResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<PurchaseResponse>> Update(
        Guid id,
        [FromBody] UpdatePurchaseRequest request,
        CancellationToken cancellationToken)
    {
        var result = await purchasingService.UpdatePurchaseAsync(id, request, cancellationToken);
        return result.Error == PurchasingError.None
            ? Ok(result.Value)
            : ToProblem(result.Error);
    }

    [HttpPatch("{id:guid}/status")]
    [Authorize(Policy = RoleAuthorizationPolicies.ConfirmReceiving)]
    [EndpointSummary("Cancel a draft purchase order")]
    [ProducesResponseType(typeof(PurchaseResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<PurchaseResponse>> UpdateStatus(
        Guid id,
        [FromBody] UpdatePurchaseStatusRequest request,
        CancellationToken cancellationToken)
    {
        var result = await purchasingService.UpdatePurchaseStatusAsync(
            id,
            request.Status,
            cancellationToken);
        return result.Error == PurchasingError.None
            ? Ok(result.Value)
            : ToProblem(result.Error);
    }

    private bool TryGetActorUserId(out Guid actorUserId)
    {
        var actorClaim = User.FindFirstValue("sub")
            ?? User.FindFirstValue(ClaimTypes.NameIdentifier);
        return Guid.TryParse(actorClaim, out actorUserId) && actorUserId != Guid.Empty;
    }

    private ObjectResult InvalidActorProblem()
    {
        return Problem(
            statusCode: StatusCodes.Status401Unauthorized,
            title: "The authenticated account identifier is invalid.");
    }

    private ObjectResult ToProblem(PurchasingError error)
    {
        return error switch
        {
            PurchasingError.NotFound => Problem(
                statusCode: StatusCodes.Status404NotFound,
                title: "Purchase order not found."),
            PurchasingError.InvalidRequest => Problem(
                statusCode: StatusCodes.Status400BadRequest,
                title: "Purchase request is invalid."),
            PurchasingError.InactiveSupplier => Problem(
                statusCode: StatusCodes.Status400BadRequest,
                title: "The supplier is inactive."),
            PurchasingError.InactiveProduct => Problem(
                statusCode: StatusCodes.Status400BadRequest,
                title: "One or more products are inactive."),
            PurchasingError.Conflict => Problem(
                statusCode: StatusCodes.Status409Conflict,
                title: "The purchase order conflicts with an existing operation."),
            PurchasingError.InvalidState => Problem(
                statusCode: StatusCodes.Status409Conflict,
                title: "The purchase order is not in an editable state."),
            _ => Problem(
                statusCode: StatusCodes.Status500InternalServerError,
                title: "An unexpected purchasing error occurred.")
        };
    }
}
