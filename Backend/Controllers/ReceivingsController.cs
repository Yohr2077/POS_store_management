using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Backend.Authorization;
using Backend.DTOs.Common;
using Backend.DTOs.Receivings;
using Backend.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Backend.Controllers;

[ApiController]
[Route("api/v1")]
public sealed class ReceivingsController(IReceivingService receivingService) : ControllerBase
{
    [HttpGet("receivings")]
    [Authorize(Policy = RoleAuthorizationPolicies.ManagePurchasing)]
    [EndpointSummary("List receiving records")]
    [ProducesResponseType(typeof(PageResponse<ReceivingListItemResponse>), StatusCodes.Status200OK)]
    public async Task<ActionResult<PageResponse<ReceivingListItemResponse>>> GetPage(
        [FromQuery, Range(1, int.MaxValue)] int page = 1,
        [FromQuery, Range(1, 100)] int pageSize = 20,
        [FromQuery, StringLength(20)] string? status = null,
        CancellationToken cancellationToken = default)
    {
        return Ok(await receivingService.GetReceivingsPageAsync(
            page,
            pageSize,
            status,
            cancellationToken));
    }

    [HttpGet("receivings/{id:guid}")]
    [Authorize(Policy = RoleAuthorizationPolicies.ManagePurchasing)]
    [EndpointSummary("Get a receiving record")]
    [ProducesResponseType(typeof(ReceivingResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ReceivingResponse>> GetById(
        Guid id,
        CancellationToken cancellationToken)
    {
        var response = await receivingService.GetReceivingByIdAsync(id, cancellationToken);
        return response is null
            ? Problem(
                statusCode: StatusCodes.Status404NotFound,
                title: "Receiving record not found.")
            : Ok(response);
    }

    [HttpPost("purchases/{purchaseId:guid}/receiving")]
    [Authorize(Policy = RoleAuthorizationPolicies.ManagePurchasing)]
    [EndpointSummary("Create a draft receiving with lot allocations")]
    [ProducesResponseType(typeof(ReceivingResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ReceivingResponse>> CreateForPurchase(
        Guid purchaseId,
        [FromBody] CreateReceivingRequest request,
        CancellationToken cancellationToken)
    {
        if (!TryGetActorUserId(out var actorUserId))
        {
            return InvalidActorProblem();
        }

        var result = await receivingService.CreateReceivingAsync(
            purchaseId,
            request,
            actorUserId,
            cancellationToken);
        if (result.Error != PurchasingError.None)
        {
            return ToProblem(result.Error);
        }

        var response = result.Value!;
        return CreatedAtAction(nameof(GetById), new { id = response.ReceivingId }, response);
    }

    [HttpPut("receivings/{id:guid}")]
    [Authorize(Policy = RoleAuthorizationPolicies.ManagePurchasing)]
    [EndpointSummary("Replace lot allocations on a draft receiving")]
    [ProducesResponseType(typeof(ReceivingResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ReceivingResponse>> Update(
        Guid id,
        [FromBody] UpdateReceivingRequest request,
        CancellationToken cancellationToken)
    {
        var result = await receivingService.UpdateReceivingAsync(
            id,
            request,
            cancellationToken);
        return result.Error == PurchasingError.None
            ? Ok(result.Value)
            : ToProblem(result.Error);
    }

    [HttpPost("receivings/{id:guid}/cancel-draft")]
    [Authorize(Policy = RoleAuthorizationPolicies.ManagePurchasing)]
    [EndpointSummary("Cancel a draft receiving while keeping its purchase open")]
    [ProducesResponseType(typeof(ReceivingResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ReceivingResponse>> CancelDraft(
        Guid id,
        CancellationToken cancellationToken)
    {
        var result = await receivingService.CancelDraftReceivingAsync(id, cancellationToken);
        return result.Error == PurchasingError.None
            ? Ok(result.Value)
            : ToProblem(result.Error);
    }

    [HttpPost("receivings/{id:guid}/cancel-zero-receipt")]
    [Authorize(Policy = RoleAuthorizationPolicies.ConfirmReceiving)]
    [EndpointSummary("Cancel a zero-receipt receiving and its purchase")]
    [ProducesResponseType(typeof(ReceivingResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ReceivingResponse>> CancelZeroReceipt(
        Guid id,
        CancellationToken cancellationToken)
    {
        var result = await receivingService.CancelZeroReceiptAsync(id, cancellationToken);
        return result.Error == PurchasingError.None
            ? Ok(result.Value)
            : ToProblem(result.Error);
    }

    [HttpPost("receivings/{id:guid}/confirm")]
    [Authorize(Policy = RoleAuthorizationPolicies.ConfirmReceiving)]
    [EndpointSummary("Confirm receiving and update inventory atomically")]
    [ProducesResponseType(typeof(ReceivingResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ReceivingResponse>> Confirm(
        Guid id,
        CancellationToken cancellationToken)
    {
        if (!TryGetActorUserId(out var actorUserId))
        {
            return InvalidActorProblem();
        }

        var result = await receivingService.ConfirmReceivingAsync(
            id,
            actorUserId,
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
                title: "Purchase or receiving record not found."),
            PurchasingError.InvalidRequest => Problem(
                statusCode: StatusCodes.Status400BadRequest,
                title: "Receiving request is invalid."),
            PurchasingError.InactiveSupplier => Problem(
                statusCode: StatusCodes.Status400BadRequest,
                title: "The supplier is inactive."),
            PurchasingError.Conflict => Problem(
                statusCode: StatusCodes.Status409Conflict,
                title: "The receiving operation conflicts with an existing record."),
            PurchasingError.InvalidState => Problem(
                statusCode: StatusCodes.Status409Conflict,
                title: "The receiving record is not in a draft state."),
            PurchasingError.ZeroReceiptRequiresCancellation => Problem(
                statusCode: StatusCodes.Status409Conflict,
                title: "A zero-receipt receiving cannot be confirmed.",
                detail: "Cancel the zero-receipt receiving and its purchase instead."),
            PurchasingError.ZeroReceiptHasPositiveQuantity => Problem(
                statusCode: StatusCodes.Status409Conflict,
                title: "Zero-receipt cancellation requires all received quantities to be zero."),
            PurchasingError.LotExpiryMismatch => Problem(
                statusCode: StatusCodes.Status409Conflict,
                title: "The lot already exists with a different ExpiryDate.",
                detail: "Existing lot expiry dates cannot be changed through Receiving."),
            PurchasingError.ExpiryPolicyChanged => Problem(
                statusCode: StatusCodes.Status409Conflict,
                title: "The category expiry policy changed after the draft was created.",
                detail: "A lot without ExpiryDate cannot be received for a category that now requires expiry."),
            PurchasingError.LotExpiryDatePassed => Problem(
                statusCode: StatusCodes.Status409Conflict,
                title: "A lot in this receiving has expired since the draft was created."),            PurchasingError.MissingLotAllocation => Problem(
                statusCode: StatusCodes.Status409Conflict,
                title: "Every positive received quantity must be assigned to a valid lot."),
            _ => Problem(
                statusCode: StatusCodes.Status500InternalServerError,
                title: "An unexpected receiving error occurred.")
        };
    }
}
