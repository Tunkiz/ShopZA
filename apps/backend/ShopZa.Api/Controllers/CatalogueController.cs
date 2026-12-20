using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ShopZa.Application.Catalogue;

namespace ShopZa.Api.Controllers;

[ApiController]
[AllowAnonymous]
[Route("api/v1")]
public sealed class CatalogueController(ICatalogueService catalogue) : ControllerBase
{
    [HttpGet("categories")]
    public async Task<IActionResult> Categories(CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "public, max-age=60";
        return Ok(await catalogue.ListCategoriesAsync(activeOnly: true, cancellationToken));
    }

    [HttpGet("products")]
    public async Task<IActionResult> Products(
        [FromQuery] Guid? categoryId, [FromQuery] string? search, CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "public, max-age=60";
        return Ok(await catalogue.ListPublicProductsAsync(categoryId, search, cancellationToken));
    }

    [HttpGet("products/{productId:guid}")]
    public async Task<IActionResult> Product(Guid productId, CancellationToken cancellationToken)
    {
        var product = await catalogue.GetPublicProductAsync(productId, cancellationToken);
        if (product is null) return NotFound();
        Response.Headers.CacheControl = "public, max-age=60";
        return Ok(product);
    }

    [HttpGet("products/{productId:guid}/offers")]
    public async Task<IActionResult> ProductOffers(Guid productId, CancellationToken cancellationToken)
    {
        var offers = await catalogue.ListPublicProductOffersAsync(productId, cancellationToken);
        if (offers is null) return NotFound();
        Response.Headers.CacheControl = "public, max-age=60";
        return Ok(offers);
    }

    [HttpGet("products/{productId:guid}/images/{imageId:guid}")]
    public async Task<IActionResult> ProductImage(
        Guid productId, Guid imageId, CancellationToken cancellationToken)
    {
        var image = await catalogue.OpenPublicImageAsync(productId, imageId, cancellationToken);
        if (image is null) return NotFound();
        Response.Headers.CacheControl = "public, max-age=300";
        Response.Headers.XContentTypeOptions = "nosniff";
        return File(image.Content, image.ContentType);
    }
}
