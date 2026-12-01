using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Backend.Authorization;
using Backend.DTOs.Common;
using Backend.DTOs.Sales;
using Backend.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Backend.Controllers;

[ApiController]
[Route("api/v1")]
[Authorize(Policy = RoleAuthorizationPolicies.AccessPos)]
public sealed class SalesController(ISalesService salesService) : ControllerBase
{
    [HttpPost("sales/checkout")]
    [EndpointSummary("Check out a POS cart with full CASH or QR payment")]
    [ProducesResponseType(typeof(SalesOrderResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<SalesOrderResponse>> Checkout(
        [FromBody] CheckoutRequest request,
        CancellationToken cancellationToken)
    {
        if (!TryGetActorUserId(out var actorUserId))
        {
            return InvalidActorProblem();
        }

        var result = await salesService.CheckoutAsync(request, actorUserId, cancellationToken);
        if (result.Error != SalesError.None)
        {
            return ToProblem(result.Error, result.ProductId);
        }

        var response = result.Value!;
        return CreatedAtAction(nameof(GetById), new { id = response.SalesOrderId }, response);
    }

    [HttpGet("sales")]
    [EndpointSummary("List sales orders (cashiers see only their own)")]
    [ProducesResponseType(typeof(PageResponse<SalesOrderListItemResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<PageResponse<SalesOrderListItemResponse>>> GetPage(
        [FromQuery, Range(1, int.MaxValue)] int page = 1,
        [FromQuery, Range(1, 100)] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        if (!TryGetActorUserId(out var actorUserId))
        {
            return InvalidActorProblem();
        }

        var result = await salesService.GetSalesOrdersPageAsync(
            actorUserId,
            page,
            pageSize,
            cancellationToken);
        return result.Error == SalesError.None
            ? Ok(result.Value)
            : ToProblem(result.Error, result.ProductId);
    }

    [HttpGet("sales/{id:guid}")]
    [EndpointSummary("Get a sales order with lines, lots and payment")]
    [ProducesResponseType(typeof(SalesOrderResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<SalesOrderResponse>> GetById(
        Guid id,
        CancellationToken cancellationToken)
    {
        if (!TryGetActorUserId(out var actorUserId))
        {
            return InvalidActorProblem();
        }

        var result = await salesService.GetSalesOrderAsync(actorUserId, id, cancellationToken);
        return result.Error == SalesError.None
            ? Ok(result.Value)
            : ToProblem(result.Error, result.ProductId);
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

    private ObjectResult ToProblem(SalesError error, Guid? productId)
    {
        var problem = error switch
        {
            SalesError.InvalidRequest => Problem(
                statusCode: StatusCodes.Status400BadRequest,
                title: "Checkout request is invalid.",
                detail: "The cart must contain 1-200 distinct products with quantities greater than 0 and at most 3 decimal places, and the payment method must be CASH or QR."),
            SalesError.InvalidActor => Problem(
                statusCode: StatusCodes.Status403Forbidden,
                title: "The account is not linked to an active employee."),
            SalesError.ProductNotFound => Problem(
                statusCode: StatusCodes.Status404NotFound,
                title: "Product not found."),
            SalesError.NotFound => Problem(
                statusCode: StatusCodes.Status404NotFound,
                title: "Sales order not found."),
            SalesError.ProductInactive => Problem(
                statusCode: StatusCodes.Status409Conflict,
                title: "The product is inactive and cannot be sold."),
            SalesError.InvalidProductPrice => Problem(
                statusCode: StatusCodes.Status409Conflict,
                title: "The product has an invalid selling price."),
            SalesError.InvalidTotal => Problem(
                statusCode: StatusCodes.Status409Conflict,
                title: "The order total must be greater than zero and within the supported range."),
            SalesError.InsufficientStock => Problem(
                statusCode: StatusCodes.Status409Conflict,
                title: "Insufficient sellable stock.",
                detail: "Expired lots, and lots without ExpiryDate in categories that require one, cannot be sold."),
            SalesError.Conflict => Problem(
                statusCode: StatusCodes.Status409Conflict,
                title: "The checkout conflicts with a concurrent change. Please retry."),
            _ => Problem(
                statusCode: StatusCodes.Status500InternalServerError,
                title: "An unexpected sales error occurred.")
        };

        if (productId.HasValue && problem.Value is ProblemDetails details)
        {
            details.Extensions["productId"] = productId.Value;
        }

        return problem;
    }
}
