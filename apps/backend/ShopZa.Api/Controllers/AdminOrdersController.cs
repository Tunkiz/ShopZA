using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using ShopZa.Api.Identity;
using ShopZa.Application.Orders;

namespace ShopZa.Api.Controllers;

[ApiController]
[Route("api/v1/admin/orders")]
[Authorize(Policy = AdminAuthorizationPolicies.AdminAccess)]
[EnableRateLimiting("admin-authentication")]
public sealed class AdminOrdersController(IAdminOrderService orders) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List([FromQuery] int page = 1, [FromQuery] int pageSize = 10,
        [FromQuery] string? status = null, [FromQuery] string? payment = null,
        [FromQuery] string? search = null, CancellationToken cancellationToken = default)
    {
        Response.Headers.CacheControl = "no-store";
        if (!Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var actorId))
            return Problem(statusCode: StatusCodes.Status403Forbidden, title: "Access denied");
        var result = await orders.ListAsync(actorId, page, pageSize, status, payment, search, cancellationToken);
        return result is null ? Problem(statusCode: 400, title: "Invalid order filters") : Ok(result);
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> Detail(Guid id, CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        if (!Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var actorId))
            return Problem(statusCode: StatusCodes.Status403Forbidden, title: "Access denied");
        var result = await orders.GetAsync(actorId, id, cancellationToken);
        return result is null ? NotFound() : Ok(result);
    }
}
