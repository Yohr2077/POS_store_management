using System.ComponentModel.DataAnnotations;
using Backend.Authorization;
using Backend.DTOs.Common;
using Backend.DTOs.Sales;
using Backend.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Backend.Controllers;

[ApiController]
[Route("api/v1/pos")]
[Authorize(Policy = RoleAuthorizationPolicies.AccessPos)]
public sealed class PosController(ISalesService salesService) : ControllerBase
{
    /// <summary>
    /// Active products with price and sellable stock. search matches Name or SKU (contains);
    /// barcode matches exactly. Both filters apply when both are given.
    /// </summary>
    [HttpGet("products")]
    [EndpointSummary("Search sellable products for the POS")]
    [ProducesResponseType(typeof(PageResponse<PosProductResponse>), StatusCodes.Status200OK)]
    public async Task<ActionResult<PageResponse<PosProductResponse>>> GetProducts(
        [FromQuery, Range(1, int.MaxValue)] int page = 1,
        [FromQuery, Range(1, 100)] int pageSize = 20,
        [FromQuery, StringLength(100)] string? search = null,
        [FromQuery, StringLength(100)] string? barcode = null,
        CancellationToken cancellationToken = default)
    {
        return Ok(await salesService.GetPosProductsPageAsync(
            page,
            pageSize,
            search,
            barcode,
            cancellationToken));
    }
}
