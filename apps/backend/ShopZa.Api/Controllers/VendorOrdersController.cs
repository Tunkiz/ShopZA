using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ShopZa.Api.Identity;
using ShopZa.Application.Vendors;
using ShopZa.Contracts.Vendors;
using ShopZa.Infrastructure.Identity;

namespace ShopZa.Api.Controllers;

[ApiController]
[Route("api/v1/vendors/me/orders")]
[Authorize(Policy = VendorAuthenticationService.Policy)]
public sealed class VendorOrdersController(IVendorOrderService orders) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List(
        [FromQuery] string? status,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 25,
        CancellationToken cancellationToken = default)
    {
        NoStore();
        var result = await orders.ListAsync(UserId(), status, page, pageSize, cancellationToken);
        return result.Failure is null
            ? Ok(result.Orders)
            : Problem(statusCode: StatusCodes.Status400BadRequest, title: "The order filter or page is invalid");
    }

    [HttpGet("{vendorOrderId:guid}")]
    public async Task<IActionResult> Get(Guid vendorOrderId, CancellationToken cancellationToken)
    {
        NoStore();
        var order = await orders.GetAsync(UserId(), vendorOrderId, cancellationToken);
        return order is null ? NotFound() : Ok(order);
    }

    [HttpPost("{vendorOrderId:guid}/accept")]
    [ValidateAntiForgeryToken]
    public Task<IActionResult> Accept(Guid vendorOrderId, CancellationToken cancellationToken) =>
        MapActionAsync(orders.AcceptAsync(UserId(), vendorOrderId, cancellationToken));

    [HttpPost("{vendorOrderId:guid}/reject")]
    [ValidateAntiForgeryToken]
    public Task<IActionResult> Reject(
        Guid vendorOrderId, VendorOrderReasonRequest? request, CancellationToken cancellationToken) =>
        MapActionAsync(orders.RejectAsync(
            UserId(), vendorOrderId, request?.Reason, cancellationToken));

    [HttpPost("{vendorOrderId:guid}/preparing")]
    [ValidateAntiForgeryToken]
    public Task<IActionResult> StartPreparing(Guid vendorOrderId, CancellationToken cancellationToken) =>
        MapActionAsync(orders.StartPreparingAsync(UserId(), vendorOrderId, cancellationToken));

    [HttpPost("{vendorOrderId:guid}/ready")]
    [ValidateAntiForgeryToken]
    public Task<IActionResult> MarkReady(Guid vendorOrderId, CancellationToken cancellationToken) =>
        MapActionAsync(orders.MarkReadyAsync(UserId(), vendorOrderId, cancellationToken));

    [HttpPost("{vendorOrderId:guid}/collected")]
    [ValidateAntiForgeryToken]
    public Task<IActionResult> MarkCollected(Guid vendorOrderId, CancellationToken cancellationToken) =>
        MapActionAsync(orders.MarkCollectedAsync(UserId(), vendorOrderId, cancellationToken));

    [HttpPost("{vendorOrderId:guid}/cancel")]
    [ValidateAntiForgeryToken]
    public Task<IActionResult> Cancel(
        Guid vendorOrderId, VendorOrderReasonRequest? request, CancellationToken cancellationToken) =>
        MapActionAsync(orders.CancelAsync(
            UserId(), vendorOrderId, request?.Reason, cancellationToken));

    private async Task<IActionResult> MapActionAsync(Task<VendorOrderActionResult> action)
    {
        NoStore();
        return (await action).Failure switch
        {
            null => NoContent(),
            VendorOrderFailure.InvalidRequest or VendorOrderFailure.InvalidReason =>
                Problem(statusCode: StatusCodes.Status400BadRequest, title: "The request is invalid"),
            VendorOrderFailure.NotFound => NotFound(),
            VendorOrderFailure.InvalidState =>
                Problem(statusCode: StatusCodes.Status409Conflict, title: "The order cannot be changed in its current state"),
            _ => throw new InvalidOperationException("Unknown vendor order failure.")
        };
    }

    private Guid UserId() => Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id)
        ? id : throw new InvalidOperationException("The vendor session has no valid user ID.");

    private void NoStore() => Response.Headers.CacheControl = "no-store";
}
