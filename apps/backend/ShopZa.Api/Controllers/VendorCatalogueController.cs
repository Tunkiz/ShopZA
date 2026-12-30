using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ShopZa.Api.Identity;
using ShopZa.Api.Filters;
using ShopZa.Application.Catalogue;
using ShopZa.Contracts.Catalogue;
using ShopZa.Infrastructure.Identity;
using ShopZa.Infrastructure.Uploads;

namespace ShopZa.Api.Controllers;

[ApiController]
[Route("api/v1/vendors/me")]
[Authorize(Policy = VendorAuthenticationService.Policy)]
public sealed class VendorCatalogueController(ICatalogueService catalogue) : ControllerBase
{
    [HttpGet("products")]
    public async Task<IActionResult> Products(
        [FromQuery] string? status, CancellationToken cancellationToken)
    {
        NoStore();
        return Ok(await catalogue.ListVendorProductsAsync(UserId(), status, cancellationToken));
    }

    [HttpPost("products")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateProduct(
        ProductSaveRequest request, CancellationToken cancellationToken)
    {
        NoStore();
        var product = await catalogue.CreateProductAsync(UserId(), request, cancellationToken);
        return product is null
            ? Problem(statusCode: StatusCodes.Status409Conflict, title: "The product cannot be created for this store")
            : CreatedAtAction(nameof(GetProduct), new { productId = product.Id }, product);
    }

    [HttpGet("products/{productId:guid}")]
    public async Task<IActionResult> GetProduct(Guid productId, CancellationToken cancellationToken)
    {
        NoStore();
        var product = await catalogue.GetVendorProductAsync(UserId(), productId, cancellationToken);
        return product is null ? NotFound() : Ok(product);
    }

    [HttpPut("products/{productId:guid}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateProduct(
        Guid productId, ProductSaveRequest request, CancellationToken cancellationToken)
    {
        NoStore();
        var product = await catalogue.UpdateProductAsync(UserId(), productId, request, cancellationToken);
        return product is null
            ? Problem(statusCode: StatusCodes.Status409Conflict, title: "The product cannot be updated in its current state")
            : Ok(product);
    }

    [HttpPost("products/{productId:guid}/submit")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SubmitProduct(Guid productId, CancellationToken cancellationToken)
    {
        NoStore();
        return MapResult(await catalogue.SubmitProductAsync(UserId(), productId, cancellationToken));
    }

    [HttpDelete("products/{productId:guid}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ArchiveProduct(Guid productId, CancellationToken cancellationToken)
    {
        NoStore();
        return MapResult(await catalogue.ArchiveProductAsync(UserId(), productId, cancellationToken));
    }

    [HttpPost("products/{productId:guid}/images")]
    [ServiceFilter(typeof(UploadRateLimitFilter))]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(5_500_000)]
    [RequestFormLimits(MultipartBodyLengthLimit = 5_500_000)]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UploadImage(
        Guid productId, [FromForm] IFormFile file, CancellationToken cancellationToken)
    {
        NoStore();
        if (file.Length is <= 0 or > 5 * 1024 * 1024)
            return Problem(statusCode: StatusCodes.Status413PayloadTooLarge, title: "Images must be 5 MB or smaller");
        try
        {
            await using var stream = file.OpenReadStream();
            var image = await catalogue.UploadProductImageAsync(UserId(), productId, file.FileName,
                file.ContentType, file.Length, stream, cancellationToken);
            return image is null
                ? Problem(statusCode: StatusCodes.Status400BadRequest, title: "Invalid image or product state")
                : image.ScanStatus == UploadScanStatus.Pending ? Accepted(image) : Ok(image);
        }
        catch (InvalidDataException)
        {
            return Problem(statusCode: StatusCodes.Status400BadRequest, title: "The image is invalid");
        }
        catch (UploadScannerUnavailableException)
        {
            return Problem(statusCode: StatusCodes.Status503ServiceUnavailable,
                title: "The image could not be scanned right now");
        }
        catch (UploadQueueFullException)
        {
            return Problem(statusCode: StatusCodes.Status429TooManyRequests, title: "Too many pending uploads");
        }
        catch (UploadAlreadyPendingException)
        {
            return Problem(statusCode: StatusCodes.Status409Conflict, title: "An image is already awaiting a safety check");
        }
        catch (UploadStateChangedException)
        {
            return Problem(statusCode: StatusCodes.Status409Conflict, title: "The product changed; reload and try again");
        }
    }

    [HttpGet("products/{productId:guid}/images/{imageId:guid}")]
    public async Task<IActionResult> ProductImage(
        Guid productId, Guid imageId, CancellationToken cancellationToken)
    {
        NoStore();
        var image = await catalogue.OpenVendorImageAsync(UserId(), productId, imageId, cancellationToken);
        if (image is null) return NotFound();
        Response.Headers.XContentTypeOptions = "nosniff";
        return File(image.Content, image.ContentType);
    }

    [HttpGet("inventory")]
    public async Task<IActionResult> Inventory(CancellationToken cancellationToken)
    {
        NoStore();
        return Ok(await catalogue.ListInventoryAsync(UserId(), cancellationToken));
    }

    [HttpPut("inventory/{inventoryId:guid}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateInventory(
        Guid inventoryId, InventoryUpdateRequest request, CancellationToken cancellationToken)
    {
        NoStore();
        return MapResult(await catalogue.UpdateInventoryAsync(UserId(), inventoryId, request, cancellationToken));
    }

    private Guid UserId() => Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id)
        ? id : throw new InvalidOperationException("The vendor session has no valid user ID.");

    private void NoStore() => Response.Headers.CacheControl = "no-store";

    private IActionResult MapResult(CatalogueResult result) => result switch
    {
        CatalogueResult.Success => NoContent(),
        CatalogueResult.NotFound => NotFound(),
        CatalogueResult.Forbidden => Forbid(),
        CatalogueResult.InvalidInput or CatalogueResult.InvalidReason =>
            Problem(statusCode: StatusCodes.Status400BadRequest, title: "The request is invalid"),
        CatalogueResult.ParcelDetailsIncomplete =>
            Problem(statusCode: StatusCodes.Status400BadRequest, title: "Enter parcel weight and packed dimensions, or select collection only"),
        CatalogueResult.InvalidState or CatalogueResult.ImagesIncomplete or CatalogueResult.Duplicate =>
            Problem(statusCode: StatusCodes.Status409Conflict, title: "The request is invalid in the current state"),
        _ => throw new InvalidOperationException("Unknown catalogue result.")
    };
}
