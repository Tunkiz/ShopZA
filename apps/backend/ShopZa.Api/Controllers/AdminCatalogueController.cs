using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ShopZa.Api.Identity;
using ShopZa.Application.Catalogue;
using ShopZa.Contracts.Catalogue;

namespace ShopZa.Api.Controllers;

[ApiController]
[Route("api/v1/admin")]
[Authorize(Policy = AdminAuthorizationPolicies.AdminAccess)]
public sealed class AdminCatalogueController(ICatalogueService catalogue) : ControllerBase
{
    [HttpGet("categories")]
    public async Task<IActionResult> Categories(
        [FromQuery] bool activeOnly = false, CancellationToken cancellationToken = default)
    {
        NoStore();
        return Ok(await catalogue.ListCategoriesAsync(activeOnly, cancellationToken));
    }

    [HttpPost("categories")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateCategory(
        CategoryRequest request, CancellationToken cancellationToken)
    {
        NoStore();
        var category = await catalogue.CreateCategoryAsync(request, cancellationToken);
        return category is null
            ? Problem(statusCode: StatusCodes.Status409Conflict, title: "The category conflicts with existing data")
            : Created("/api/v1/admin/categories", category);
    }

    [HttpPut("categories/{categoryId:guid}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateCategory(
        Guid categoryId, CategoryRequest request, CancellationToken cancellationToken)
    {
        NoStore();
        var category = await catalogue.UpdateCategoryAsync(categoryId, request, cancellationToken);
        return category is null
            ? Problem(statusCode: StatusCodes.Status409Conflict, title: "The category cannot be updated")
            : Ok(category);
    }

    [HttpGet("products")]
    public async Task<IActionResult> Products(
        [FromQuery] string? status, CancellationToken cancellationToken)
    {
        NoStore();
        return Ok(await catalogue.ListAdminProductsAsync(status, cancellationToken));
    }

    [HttpGet("products/parcel-details-needed-count")]
    public async Task<IActionResult> ParcelDetailsNeededCount(CancellationToken cancellationToken)
    {
        NoStore();
        return Ok(new { count = await catalogue.CountApprovedProductsMissingParcelDetailsAsync(cancellationToken) });
    }

    [HttpGet("products/{productId:guid}/images/{imageId:guid}")]
    public async Task<IActionResult> ProductImage(
        Guid productId, Guid imageId, CancellationToken cancellationToken)
    {
        NoStore();
        var image = await catalogue.OpenAdminImageAsync(productId, imageId, cancellationToken);
        if (image is null) return NotFound();
        Response.Headers.XContentTypeOptions = "nosniff";
        return File(image.Content, image.ContentType);
    }

    [HttpPost("products/{productId:guid}/review")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ReviewProduct(
        Guid productId, ProductReviewRequest request, CancellationToken cancellationToken)
    {
        NoStore();
        return MapResult(await catalogue.ReviewProductAsync(
            UserId(), productId, request.Approved, request.Reason, cancellationToken));
    }

    [HttpGet("product-groups")]
    public async Task<IActionResult> ProductGroups(CancellationToken cancellationToken)
    {
        NoStore();
        return Ok(await catalogue.ListProductGroupsAsync(cancellationToken));
    }

    [HttpPost("product-groups")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateProductGroup(
        ProductGroupRequest request, CancellationToken cancellationToken)
    {
        NoStore();
        var group = await catalogue.CreateProductGroupAsync(request, cancellationToken);
        return group is null
            ? Problem(statusCode: StatusCodes.Status409Conflict, title: "The product group conflicts with existing data")
            : Created("/api/v1/admin/product-groups", group);
    }

    [HttpPut("product-groups/{groupId:guid}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateProductGroup(
        Guid groupId, ProductGroupRequest request, CancellationToken cancellationToken)
    {
        NoStore();
        var group = await catalogue.UpdateProductGroupAsync(groupId, request, cancellationToken);
        return group is null
            ? Problem(statusCode: StatusCodes.Status409Conflict, title: "The product group cannot be updated")
            : Ok(group);
    }

    [HttpPut("products/{productId:guid}/group")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AssignProductGroup(
        Guid productId, ProductGroupAssignmentRequest request, CancellationToken cancellationToken)
    {
        NoStore();
        return MapResult(await catalogue.AssignProductGroupAsync(
            productId, request.ProductGroupId, cancellationToken));
    }

    private Guid UserId() => Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id)
        ? id : throw new InvalidOperationException("The administrator session has no valid user ID.");

    private void NoStore() => Response.Headers.CacheControl = "no-store";

    private IActionResult MapResult(CatalogueResult result) => result switch
    {
        CatalogueResult.Success => NoContent(),
        CatalogueResult.NotFound => NotFound(),
        CatalogueResult.Forbidden => Forbid(),
        CatalogueResult.InvalidInput or CatalogueResult.InvalidReason =>
            Problem(statusCode: StatusCodes.Status400BadRequest, title: "The request is invalid"),
        CatalogueResult.InvalidState or CatalogueResult.ImagesIncomplete or CatalogueResult.Duplicate =>
            Problem(statusCode: StatusCodes.Status409Conflict, title: "The request is invalid in the current state"),
        _ => throw new InvalidOperationException("Unknown catalogue result.")
    };
}
