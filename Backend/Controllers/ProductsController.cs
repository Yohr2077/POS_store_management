using System.ComponentModel.DataAnnotations;
using Backend.Authorization;
using Backend.DTOs.Catalog;
using Backend.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Backend.Controllers;

[ApiController]
[Route("api/v1/products")]
[Authorize(Policy = RoleAuthorizationPolicies.ViewProducts)]
public sealed class ProductsController(IProductService productService)
    : ControllerBase
{
    [HttpGet]
    [EndpointSummary("Search and page products")]
    [ProducesResponseType(typeof(CatalogPageResponse<ProductResponse>), StatusCodes.Status200OK)]
    public async Task<ActionResult<CatalogPageResponse<ProductResponse>>> GetPage(
        [FromQuery, Range(1, int.MaxValue)] int page = 1,
        [FromQuery, Range(1, 100)] int pageSize = 20,
        [FromQuery, StringLength(100)] string? search = null,
        [FromQuery] Guid? categoryId = null,
        [FromQuery] bool? isActive = null,
        CancellationToken cancellationToken = default)
    {
        return Ok(await productService.GetPageAsync(
            page,
            pageSize,
            search,
            categoryId,
            isActive,
            cancellationToken));
    }

    [HttpGet("{id:guid}")]
    [EndpointSummary("Get a product")]
    [ProducesResponseType(typeof(ProductResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ProductResponse>> GetById(
        Guid id,
        CancellationToken cancellationToken)
    {
        var response = await productService.GetByIdAsync(id, cancellationToken);
        return response is null
            ? Problem(
                statusCode: StatusCodes.Status404NotFound,
                title: "Product not found.")
            : Ok(response);
    }

    [HttpPost]
    [Authorize(Policy = RoleAuthorizationPolicies.ManageProducts)]
    [EndpointSummary("Create a product")]
    [ProducesResponseType(typeof(ProductResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ProductResponse>> Create(
        [FromBody] ProductCreateRequest request,
        CancellationToken cancellationToken)
    {
        var result = await productService.CreateAsync(request, cancellationToken);
        if (result.Error != CatalogError.None)
        {
            return ToProblem(result.Error);
        }

        var response = result.Value!;
        return CreatedAtAction(
            nameof(GetById),
            new { id = response.ProductId },
            response);
    }

    [HttpPut("{id:guid}")]
    [Authorize(Policy = RoleAuthorizationPolicies.ManageProducts)]
    [EndpointSummary("Update a product")]
    [ProducesResponseType(typeof(ProductResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ProductResponse>> Update(
        Guid id,
        [FromBody] ProductUpdateRequest request,
        CancellationToken cancellationToken)
    {
        var result = await productService.UpdateAsync(id, request, cancellationToken);
        return result.Error == CatalogError.None
            ? Ok(result.Value)
            : ToProblem(result.Error);
    }

    [HttpPatch("{id:guid}/status")]
    [Authorize(Policy = RoleAuthorizationPolicies.ManageProducts)]
    [EndpointSummary("Enable or discontinue a product")]
    [ProducesResponseType(typeof(ProductResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ProductResponse>> SetActive(
        Guid id,
        [FromBody] ProductStatusRequest request,
        CancellationToken cancellationToken)
    {
        var result = await productService.SetActiveAsync(
            id,
            request.IsActive,
            cancellationToken);
        return result.Error == CatalogError.None
            ? Ok(result.Value)
            : ToProblem(result.Error);
    }

    private ObjectResult ToProblem(CatalogError error)
    {
        return error switch
        {
            CatalogError.NotFound => Problem(
                statusCode: StatusCodes.Status404NotFound,
                title: "Product not found."),
            CatalogError.InvalidSku => Problem(
                statusCode: StatusCodes.Status400BadRequest,
                title: "SKU or barcode is invalid."),
            CatalogError.InvalidUnitName => Problem(
                statusCode: StatusCodes.Status400BadRequest,
                title: "UnitName is required and must be 1 to 50 characters after trimming."),
            CatalogError.InvalidName => Problem(
                statusCode: StatusCodes.Status400BadRequest,
                title: "Product name or description is invalid."),
            CatalogError.InvalidPrice => Problem(
                statusCode: StatusCodes.Status400BadRequest,
                title: "SellingPrice must be a non-negative decimal(18,2) value."),
            CatalogError.InvalidCategory => Problem(
                statusCode: StatusCodes.Status400BadRequest,
                title: "CategoryId is invalid."),
            CatalogError.InactiveCategory => Problem(
                statusCode: StatusCodes.Status400BadRequest,
                title: "A new product assignment requires an active category."),
            CatalogError.DuplicateSku => Problem(
                statusCode: StatusCodes.Status409Conflict,
                title: "A product with this SKU already exists."),
            CatalogError.DuplicateBarcode => Problem(
                statusCode: StatusCodes.Status409Conflict,
                title: "A product with this barcode already exists."),
            CatalogError.Conflict => Problem(
                statusCode: StatusCodes.Status409Conflict,
                title: "The SKU or barcode conflicts with another product."),
            CatalogError.ProductCategoryChanged => Problem(
                statusCode: StatusCodes.Status409Conflict,
                title: "The product category changed while the update was processed.",
                detail: "Reload the product and retry the update."),
            CatalogError.ProductExpiryConflict => Problem(
                statusCode: StatusCodes.Status409Conflict,
                title: "Product cannot be moved to a category that requires expiry dates.",
                detail: "Positive inventory exists without a LotId or on a Lot with no ExpiryDate."),
            _ => Problem(
                statusCode: StatusCodes.Status500InternalServerError,
                title: "An unexpected catalog error occurred.")
        };
    }
}
