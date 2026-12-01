using System.ComponentModel.DataAnnotations;
using Backend.Authorization;
using Backend.DTOs.Catalog;
using Backend.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Backend.Controllers;

[ApiController]
[Route("api/v1/categories")]
[Authorize(Policy = RoleAuthorizationPolicies.ManageProducts)]
public sealed class CategoriesController(ICategoryService categoryService)
    : ControllerBase
{
    [HttpGet]
    [EndpointSummary("List product categories")]
    [ProducesResponseType(typeof(CatalogPageResponse<CategoryResponse>), StatusCodes.Status200OK)]
    public async Task<ActionResult<CatalogPageResponse<CategoryResponse>>> GetPage(
        [FromQuery, Range(1, int.MaxValue)] int page = 1,
        [FromQuery, Range(1, 100)] int pageSize = 20,
        [FromQuery, StringLength(100)] string? search = null,
        [FromQuery] bool? isActive = null,
        CancellationToken cancellationToken = default)
    {
        return Ok(await categoryService.GetPageAsync(
            page,
            pageSize,
            search,
            isActive,
            cancellationToken));
    }

    [HttpGet("{id:guid}")]
    [EndpointSummary("Get a category")]
    [ProducesResponseType(typeof(CategoryResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<CategoryResponse>> GetById(
        Guid id,
        CancellationToken cancellationToken)
    {
        var response = await categoryService.GetByIdAsync(id, cancellationToken);
        return response is null
            ? Problem(
                statusCode: StatusCodes.Status404NotFound,
                title: "Category not found.")
            : Ok(response);
    }

    [HttpPost]
    [EndpointSummary("Create a category")]
    [ProducesResponseType(typeof(CategoryResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<CategoryResponse>> Create(
        [FromBody] CategoryCreateRequest request,
        CancellationToken cancellationToken)
    {
        var result = await categoryService.CreateAsync(request, cancellationToken);
        if (result.Error != CatalogError.None)
        {
            return ToProblem(result.Error);
        }

        var response = result.Value!;
        return CreatedAtAction(
            nameof(GetById),
            new { id = response.CategoryId },
            response);
    }

    [HttpPut("{id:guid}")]
    [EndpointSummary("Update a category")]
    [ProducesResponseType(typeof(CategoryResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<CategoryResponse>> Update(
        Guid id,
        [FromBody] CategoryUpdateRequest request,
        CancellationToken cancellationToken)
    {
        var result = await categoryService.UpdateAsync(id, request, cancellationToken);
        return result.Error == CatalogError.None
            ? Ok(result.Value)
            : ToProblem(result.Error);
    }

    [HttpPatch("{id:guid}/status")]
    [EndpointSummary("Enable or disable a category")]
    [ProducesResponseType(typeof(CategoryResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<CategoryResponse>> SetActive(
        Guid id,
        [FromBody] CategoryStatusRequest request,
        CancellationToken cancellationToken)
    {
        var result = await categoryService.SetActiveAsync(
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
                title: "Category not found."),
            CatalogError.InvalidName => Problem(
                statusCode: StatusCodes.Status400BadRequest,
                title: "Category name or description is invalid."),
            CatalogError.DuplicateName => Problem(
                statusCode: StatusCodes.Status409Conflict,
                title: "A category with this name already exists."),
            CatalogError.CategoryExpiryConflict => Problem(
                statusCode: StatusCodes.Status409Conflict,
                title: "Category cannot require expiry dates while stock is not verifiably assigned to valid lots.",
                detail: "Positive inventory exists without a LotId or on a Lot with no ExpiryDate."),
            _ => Problem(
                statusCode: StatusCodes.Status500InternalServerError,
                title: "An unexpected catalog error occurred.")
        };
    }
}
