using System.ComponentModel.DataAnnotations;
using Backend.Authorization;
using Backend.DTOs.Common;
using Backend.DTOs.Inventory;
using Backend.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Backend.Controllers;

[ApiController]
[Route("api/v1/inventory")]
[Authorize(Policy = RoleAuthorizationPolicies.ViewInventoryReports)]
public sealed class InventoryController(IInventoryService inventoryService) : ControllerBase
{
    [HttpGet]
    [EndpointSummary("List current inventory")]
    [ProducesResponseType(typeof(PageResponse<InventoryResponse>), StatusCodes.Status200OK)]
    public async Task<ActionResult<PageResponse<InventoryResponse>>> GetInventory(
        [FromQuery, Range(1, int.MaxValue)] int page = 1,
        [FromQuery, Range(1, 100)] int pageSize = 20,
        [FromQuery, StringLength(100)] string? search = null,
        CancellationToken cancellationToken = default)
    {
        return Ok(await inventoryService.GetInventoryPageAsync(
            page,
            pageSize,
            search,
            cancellationToken));
    }

    [HttpGet("{productId:guid}")]
    [EndpointSummary("Get inventory for a product")]
    [ProducesResponseType(typeof(InventoryResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<InventoryResponse>> GetByProductId(
        Guid productId,
        CancellationToken cancellationToken)
    {
        var response = await inventoryService.GetInventoryByProductIdAsync(
            productId,
            cancellationToken);
        return response is null
            ? Problem(
                statusCode: StatusCodes.Status404NotFound,
                title: "Product not found.")
            : Ok(response);
    }

    [HttpGet("transactions")]
    [EndpointSummary("List immutable stock movements")]
    [ProducesResponseType(typeof(PageResponse<StockMovementResponse>), StatusCodes.Status200OK)]
    public async Task<ActionResult<PageResponse<StockMovementResponse>>> GetTransactions(
        [FromQuery, Range(1, int.MaxValue)] int page = 1,
        [FromQuery, Range(1, 100)] int pageSize = 20,
        [FromQuery] Guid? productId = null,
        [FromQuery] Guid? receivingId = null,
        CancellationToken cancellationToken = default)
    {
        return Ok(await inventoryService.GetMovementsPageAsync(
            page,
            pageSize,
            productId,
            receivingId,
            cancellationToken));
    }

    [HttpGet("transactions/{id:guid}")]
    [EndpointSummary("Get a stock movement")]
    [ProducesResponseType(typeof(StockMovementResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<StockMovementResponse>> GetTransactionById(
        Guid id,
        CancellationToken cancellationToken)
    {
        var response = await inventoryService.GetMovementByIdAsync(id, cancellationToken);
        return response is null
            ? Problem(
                statusCode: StatusCodes.Status404NotFound,
                title: "Stock movement not found.")
            : Ok(response);
    }
}
