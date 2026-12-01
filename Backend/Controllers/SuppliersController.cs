using System.ComponentModel.DataAnnotations;
using Backend.Authorization;
using Backend.DTOs.Catalog;
using Backend.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Backend.Controllers;

[ApiController]
[Route("api/v1/suppliers")]
public sealed class SuppliersController(ISupplierService supplierService)
    : ControllerBase
{
    [HttpGet]
    [Authorize(Policy = RoleAuthorizationPolicies.ManagePurchasing)]
    [EndpointSummary("List suppliers")]
    [ProducesResponseType(typeof(CatalogPageResponse<SupplierResponse>), StatusCodes.Status200OK)]
    public async Task<ActionResult<CatalogPageResponse<SupplierResponse>>> GetPage(
        [FromQuery, Range(1, int.MaxValue)] int page = 1,
        [FromQuery, Range(1, 100)] int pageSize = 20,
        [FromQuery, StringLength(100)] string? search = null,
        [FromQuery] bool? isActive = null,
        CancellationToken cancellationToken = default)
    {
        return Ok(await supplierService.GetPageAsync(
            page,
            pageSize,
            search,
            isActive,
            cancellationToken));
    }

    [HttpGet("{id:guid}")]
    [Authorize(Policy = RoleAuthorizationPolicies.ManagePurchasing)]
    [EndpointSummary("Get a supplier")]
    [ProducesResponseType(typeof(SupplierResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<SupplierResponse>> GetById(
        Guid id,
        CancellationToken cancellationToken)
    {
        var response = await supplierService.GetByIdAsync(id, cancellationToken);
        return response is null
            ? Problem(
                statusCode: StatusCodes.Status404NotFound,
                title: "Supplier not found.")
            : Ok(response);
    }

    [HttpPost]
    [Authorize(Policy = RoleAuthorizationPolicies.ManageProducts)]
    [EndpointSummary("Create a supplier")]
    [ProducesResponseType(typeof(SupplierResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<SupplierResponse>> Create(
        [FromBody] SupplierCreateRequest request,
        CancellationToken cancellationToken)
    {
        var result = await supplierService.CreateAsync(request, cancellationToken);
        if (result.Error != CatalogError.None)
        {
            return ToProblem(result.Error);
        }

        var response = result.Value!;
        return CreatedAtAction(
            nameof(GetById),
            new { id = response.SupplierId },
            response);
    }

    [HttpPut("{id:guid}")]
    [Authorize(Policy = RoleAuthorizationPolicies.ManageProducts)]
    [EndpointSummary("Update supplier contact details")]
    [ProducesResponseType(typeof(SupplierResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<SupplierResponse>> Update(
        Guid id,
        [FromBody] SupplierUpdateRequest request,
        CancellationToken cancellationToken)
    {
        var result = await supplierService.UpdateAsync(id, request, cancellationToken);
        return result.Error == CatalogError.None
            ? Ok(result.Value)
            : ToProblem(result.Error);
    }

    [HttpPatch("{id:guid}/status")]
    [Authorize(Policy = RoleAuthorizationPolicies.ManageProducts)]
    [EndpointSummary("Enable or end cooperation with a supplier")]
    [ProducesResponseType(typeof(SupplierResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<SupplierResponse>> SetActive(
        Guid id,
        [FromBody] SupplierStatusRequest request,
        CancellationToken cancellationToken)
    {
        var result = await supplierService.SetActiveAsync(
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
                title: "Supplier not found."),
            CatalogError.InvalidSupplier => Problem(
                statusCode: StatusCodes.Status400BadRequest,
                title: "Supplier fields are invalid."),
            CatalogError.DuplicateName => Problem(
                statusCode: StatusCodes.Status409Conflict,
                title: "A supplier with this name already exists."),
            _ => Problem(
                statusCode: StatusCodes.Status500InternalServerError,
                title: "An unexpected catalog error occurred.")
        };
    }
}
