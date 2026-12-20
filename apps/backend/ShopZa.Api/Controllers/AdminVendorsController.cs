using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using ShopZa.Api.Identity;
using ShopZa.Application.Identity;
using ShopZa.Contracts.Vendors;

namespace ShopZa.Api.Controllers;

[ApiController]
[Route("api/v1/admin")]
[Authorize(Policy = AdminAuthorizationPolicies.AdminAccess)]
[EnableRateLimiting("admin-authentication")]
public sealed class AdminVendorsController(IVendorOnboardingService onboarding) : ControllerBase
{
    [HttpGet("vendors")]
    public async Task<IActionResult> Vendors([FromQuery] string? status, CancellationToken cancellationToken)
    {
        NoStore();
        return Ok(await onboarding.ListVendorsAsync(status, cancellationToken));
    }

    [HttpGet("vendors/{vendorId:guid}")]
    public async Task<IActionResult> Vendor(Guid vendorId, CancellationToken cancellationToken)
    {
        NoStore();
        var vendor = await onboarding.GetVendorAsync(vendorId, cancellationToken);
        return vendor is null ? NotFound() : Ok(vendor);
    }

    [HttpGet("vendors/{vendorId:guid}/documents/{documentId:guid}")]
    public async Task<IActionResult> Document(
        Guid vendorId, Guid documentId, CancellationToken cancellationToken)
    {
        NoStore();
        var document = await onboarding.OpenDocumentAsync(null, vendorId, documentId, cancellationToken);
        if (document is null) return NotFound();
        Response.Headers.XContentTypeOptions = "nosniff";
        return File(document.Content, document.ContentType, document.FileName);
    }

    [HttpPost("vendors/{vendorId:guid}/documents/{documentId:guid}/verify")]
    [ValidateAntiForgeryToken]
    public Task<IActionResult> VerifyDocument(
        Guid vendorId, Guid documentId, VendorDocumentReviewRequest request, CancellationToken cancellationToken) =>
        ReviewDocumentAsync(vendorId, documentId, true, request.Note, cancellationToken);

    [HttpPost("vendors/{vendorId:guid}/documents/{documentId:guid}/reject")]
    [ValidateAntiForgeryToken]
    public Task<IActionResult> RejectDocument(
        Guid vendorId, Guid documentId, VendorDocumentReviewRequest request, CancellationToken cancellationToken) =>
        ReviewDocumentAsync(vendorId, documentId, false, request.Note, cancellationToken);

    [HttpPost("vendors/{vendorId:guid}/approve")]
    [ValidateAntiForgeryToken]
    public Task<IActionResult> ApproveVendor(Guid vendorId, CancellationToken cancellationToken) =>
        ReviewVendorAsync(vendorId, true, null, cancellationToken);

    [HttpPost("vendors/{vendorId:guid}/reject")]
    [ValidateAntiForgeryToken]
    public Task<IActionResult> RejectVendor(
        Guid vendorId, VendorReviewReasonRequest request, CancellationToken cancellationToken) =>
        ReviewVendorAsync(vendorId, false, request.Reason, cancellationToken);

    [HttpGet("stores")]
    public async Task<IActionResult> Stores([FromQuery] string? status, CancellationToken cancellationToken)
    {
        NoStore();
        return Ok(await onboarding.ListStoresAsync(status, cancellationToken));
    }

    [HttpPost("stores/{storeId:guid}/approve")]
    [ValidateAntiForgeryToken]
    public Task<IActionResult> ApproveStore(Guid storeId, CancellationToken cancellationToken) =>
        ReviewStoreAsync(storeId, true, null, cancellationToken);

    [HttpPost("stores/{storeId:guid}/reject")]
    [ValidateAntiForgeryToken]
    public Task<IActionResult> RejectStore(
        Guid storeId, VendorReviewReasonRequest request, CancellationToken cancellationToken) =>
        ReviewStoreAsync(storeId, false, request.Reason, cancellationToken);

    private async Task<IActionResult> ReviewDocumentAsync(
        Guid vendorId, Guid documentId, bool verified, string? note, CancellationToken cancellationToken)
    {
        NoStore();
        if (!Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var actorId))
            return Problem(statusCode: StatusCodes.Status403Forbidden, title: "Access denied");
        var result = await onboarding.ReviewDocumentAsync(actorId, vendorId, documentId, verified, note, cancellationToken);
        return VendorOnboardingController.MapReviewResult(result);
    }

    private async Task<IActionResult> ReviewVendorAsync(
        Guid vendorId, bool approved, string? reason, CancellationToken cancellationToken)
    {
        NoStore();
        if (!Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var actorId))
            return Problem(statusCode: StatusCodes.Status403Forbidden, title: "Access denied");
        var result = await onboarding.ReviewVendorAsync(actorId, vendorId, approved, reason, cancellationToken);
        return VendorOnboardingController.MapReviewResult(result);
    }

    private async Task<IActionResult> ReviewStoreAsync(
        Guid storeId, bool approved, string? reason, CancellationToken cancellationToken)
    {
        NoStore();
        if (!Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var actorId))
            return Problem(statusCode: StatusCodes.Status403Forbidden, title: "Access denied");
        var result = await onboarding.ReviewStoreAsync(actorId, storeId, approved, reason, cancellationToken);
        return VendorOnboardingController.MapReviewResult(result);
    }

    private void NoStore() => Response.Headers.CacheControl = "no-store";
}
