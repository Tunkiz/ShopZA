using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ShopZa.Application.Shopping;
using ShopZa.Contracts.Shopping;

namespace ShopZa.Api.Controllers;

[ApiController]
[Route("api/v1/carts")]
public sealed class CartsController(ICartService carts) : ControllerBase
{
    [HttpGet("me")]
    public async Task<IActionResult> Get(CancellationToken cancellationToken)
    {
        var result = await carts.GetAsync(CurrentCustomerId(), GuestToken(), cancellationToken);
        return Ok(result.Cart);
    }

    [HttpPost("me/items")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Add(AddCartItemRequest request, CancellationToken cancellationToken)
    {
        var result = await carts.AddAsync(CurrentCustomerId(), GuestToken(), request, cancellationToken);
        return result.Failure is null
            ? Ok(result.Cart)
            : CartProblem(result.Failure.Value);
    }

    [HttpPut("me/items/{cartItemId:guid}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Update(Guid cartItemId, UpdateCartItemRequest request, CancellationToken cancellationToken)
    {
        var result = await carts.UpdateAsync(CurrentCustomerId(), GuestToken(), cartItemId, request, cancellationToken);
        return result.Failure is null
            ? Ok(result.Cart)
            : CartProblem(result.Failure.Value);
    }

    [HttpDelete("me/items/{cartItemId:guid}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Remove(Guid cartItemId, CancellationToken cancellationToken)
    {
        var result = await carts.RemoveAsync(CurrentCustomerId(), GuestToken(), cartItemId, cancellationToken);
        return result.Failure is null
            ? Ok(result.Cart)
            : CartProblem(result.Failure.Value);
    }

    [HttpPost("me/merge")]
    [Authorize(Roles = "Customer")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Merge(MergeGuestCartRequest request, CancellationToken cancellationToken)
    {
        var customerId = CurrentCustomerId();
        if (!customerId.HasValue)
            return Problem(statusCode: StatusCodes.Status401Unauthorized, title: "Authentication required");
        var result = await carts.MergeAsync(customerId.Value, request.GuestCartToken, cancellationToken);
        return result.Failure is null
            ? Ok(result.Cart)
            : CartProblem(result.Failure.Value);
    }

    private Guid? CurrentCustomerId()
        => Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : null;

    private string? GuestToken()
        => Request.Headers.TryGetValue("X-ShopZa-Cart-Token", out var values)
            ? values.FirstOrDefault()
            : null;

    private IActionResult CartProblem(CartFailure failure) => failure switch
    {
        CartFailure.InvalidQuantity => Problem(statusCode: StatusCodes.Status400BadRequest, title: "Quantity must be greater than zero"),
        CartFailure.ProductNotFound => Problem(statusCode: StatusCodes.Status404NotFound, title: "Product not found"),
        CartFailure.ProductUnavailable => Problem(statusCode: StatusCodes.Status409Conflict, title: "Product unavailable"),
        CartFailure.StoreUnavailable => Problem(statusCode: StatusCodes.Status409Conflict, title: "Store unavailable"),
        CartFailure.InsufficientStock => Problem(statusCode: StatusCodes.Status409Conflict, title: "Not enough stock"),
        CartFailure.CartItemNotFound => Problem(statusCode: StatusCodes.Status404NotFound, title: "Cart item not found"),
        CartFailure.GuestCartNotFound => Problem(statusCode: StatusCodes.Status404NotFound, title: "Guest cart not found"),
        _ => Problem(statusCode: StatusCodes.Status500InternalServerError, title: "Cart operation failed")
    };
}
