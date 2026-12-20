using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ShopZa.Application.Discovery;
using ShopZa.Contracts.Discovery;

namespace ShopZa.Api.Controllers;

[ApiController]
[AllowAnonymous]
[Route("api/v1/discovery")]
public sealed class DiscoveryController(IDiscoveryService discovery) : ControllerBase
{
    private const decimal MaximumPrice = 9_999_999_999.99m;

    [HttpGet("home")]
    public async Task<IActionResult> Home(
        [FromQuery] string? city, [FromQuery] string? province, CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "public, max-age=60";
        return Ok(await discovery.GetHomeAsync(city, province, cancellationToken));
    }

    [HttpGet("products")]
    public async Task<IActionResult> Products(
        [FromQuery] DiscoverySearchRequest request, CancellationToken cancellationToken)
    {
        if (request.MinPrice is < 0 or > MaximumPrice ||
            request.MaxPrice is < 0 or > MaximumPrice)
            return BadRequest(new ProblemDetails
            {
                Title = "Prices must be between 0 and 9999999999.99.",
                Status = 400
            });
        if (request.MinPrice is { } min && request.MaxPrice is { } max && min > max)
            return BadRequest(new ProblemDetails { Title = "Minimum price must not exceed maximum price.", Status = 400 });
        if (request.Sort is not null &&
            request.Sort.Trim().ToLowerInvariant() is not
                ("relevance" or "price-low-to-high" or "price-high-to-low" or "popular" or "recent"))
            return BadRequest(new ProblemDetails { Title = "The requested sort order is not supported.", Status = 400 });
        if (request.DeliverableOnly &&
            (string.IsNullOrWhiteSpace(request.DeliveryCity) ||
             string.IsNullOrWhiteSpace(request.DeliveryProvince)))
            return BadRequest(new ProblemDetails
            {
                Title = "A city and province are required to filter delivery coverage.",
                Status = 400
            });
        Response.Headers.CacheControl = "public, max-age=60";
        return Ok(await discovery.SearchProductsAsync(request, cancellationToken));
    }

    [HttpGet("stores")]
    public async Task<IActionResult> Stores(
        [FromQuery] string? search, [FromQuery] string? city, [FromQuery] string? province,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 24,
        CancellationToken cancellationToken = default)
    {
        if (page is < 1 or > 100000 || pageSize is < 1 or > 48)
            return BadRequest(new ProblemDetails
            {
                Title = "Page must be positive and page size must be between 1 and 48.",
                Status = 400
            });
        Response.Headers.CacheControl = "public, max-age=60";
        return Ok(await discovery.SearchStoresAsync(search, city, province, page, pageSize, cancellationToken));
    }

    [HttpGet("stores/{slug}")]
    public async Task<IActionResult> Store(string slug, CancellationToken cancellationToken)
    {
        var store = await discovery.GetStoreAsync(slug, cancellationToken);
        if (store is null) return NotFound();
        Response.Headers.CacheControl = "public, max-age=60";
        return Ok(store);
    }

    [HttpGet("filters")]
    public async Task<IActionResult> Filters(CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "public, max-age=60";
        return Ok(await discovery.GetFilterOptionsAsync(cancellationToken));
    }
}
