using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using ShopZa.Api.Identity;
using ShopZa.Api.Filters;
using ShopZa.Application.Vendors;
using ShopZa.Contracts.Vendors;
using ShopZa.Infrastructure.Identity;
using ShopZa.Infrastructure.Uploads;

namespace ShopZa.Api.Controllers;

[ApiController]
[Route("api/v1/vendors/me")]
[Authorize(Policy = VendorAuthenticationService.PortalPolicy)]
[EnableRateLimiting("authentication")]
public sealed class VendorOnboardingController(
    IVendorOnboardingService onboarding,
    VendorOnboardingPolicy policy) : ControllerBase
{
    [HttpGet("agreement")]
    public IActionResult Agreement()
    {
        NoStore();
        return string.IsNullOrWhiteSpace(policy.AgreementVersion)
            ? Problem(statusCode: StatusCodes.Status503ServiceUnavailable, title: "Vendor agreements are unavailable")
            : Ok(new { version = policy.AgreementVersion });
    }

    [HttpGet]
    public async Task<IActionResult> Application(CancellationToken cancellationToken)
    {
        NoStore();
        var application = await onboarding.GetMyApplicationAsync(UserId(), cancellationToken);
        return application is null ? NotFound() : Ok(application);
    }

    [HttpPut]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveDraft(
        VendorApplicationDraftRequest request, CancellationToken cancellationToken)
    {
        NoStore();
        var application = await onboarding.SaveDraftAsync(UserId(), request, cancellationToken);
        return application is null
            ? Problem(statusCode: StatusCodes.Status409Conflict, title: "The application cannot be edited in its current state")
            : Ok(application);
    }

    [HttpPost("submit")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Submit(
        VendorApplicationSubmitRequest request, CancellationToken cancellationToken)
    {
        NoStore();
        return MapReviewResult(await onboarding.SubmitAsync(UserId(), request.AgreementVersion, cancellationToken));
    }

    [HttpPost("documents")]
    [ServiceFilter(typeof(UploadRateLimitFilter))]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(5_500_000)]
    [RequestFormLimits(MultipartBodyLengthLimit = 5_500_000)]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UploadDocument(
        [FromForm] string documentType, [FromForm] IFormFile file, CancellationToken cancellationToken)
    {
        NoStore();
        if (file.Length is <= 0 or > 5 * 1024 * 1024)
            return Problem(statusCode: StatusCodes.Status413PayloadTooLarge, title: "Documents must be 5 MB or smaller");
        try
        {
            await using var stream = file.OpenReadStream();
            var document = await onboarding.UploadDocumentAsync(UserId(), documentType, file.FileName,
                file.ContentType, file.Length, stream, cancellationToken);
            return document is null
                ? Problem(statusCode: StatusCodes.Status400BadRequest, title: "Invalid document or application state")
                : document.ScanStatus == UploadScanStatus.Pending ? Accepted(document) : Ok(document);
        }
        catch (InvalidDataException)
        {
            return Problem(statusCode: StatusCodes.Status400BadRequest, title: "The document is invalid");
        }
        catch (UploadScannerUnavailableException)
        {
            return Problem(statusCode: StatusCodes.Status503ServiceUnavailable,
                title: "The document could not be scanned right now");
        }
        catch (UploadQueueFullException)
        {
            return Problem(statusCode: StatusCodes.Status429TooManyRequests, title: "Too many pending uploads");
        }
        catch (UploadAlreadyPendingException)
        {
            return Problem(statusCode: StatusCodes.Status409Conflict, title: "A document is already awaiting a safety check");
        }
        catch (UploadStateChangedException)
        {
            return Problem(statusCode: StatusCodes.Status409Conflict, title: "The application changed; reload and try again");
        }
    }

    [HttpGet("documents/{documentId:guid}")]
    public async Task<IActionResult> DownloadDocument(Guid documentId, CancellationToken cancellationToken)
    {
        NoStore();
        var document = await onboarding.OpenDocumentAsync(UserId(), null, documentId, cancellationToken);
        if (document is null) return NotFound();
        Response.Headers.XContentTypeOptions = "nosniff";
        return File(document.Content, document.ContentType, document.FileName);
    }

    [HttpGet("stores")]
    public async Task<IActionResult> Stores(CancellationToken cancellationToken)
    {
        NoStore();
        return Ok(await onboarding.GetMyStoresAsync(UserId(), cancellationToken));
    }

    [HttpPost("stores")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateStore(
        VendorStoreRequest request, CancellationToken cancellationToken)
    {
        NoStore();
        var store = await onboarding.CreateStoreAsync(UserId(), request, cancellationToken);
        return store is null
            ? Problem(statusCode: StatusCodes.Status409Conflict, title: "The store cannot be created in the current state")
            : Accepted(store);
    }

    [HttpPut("stores/{storeId:guid}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateStore(
        Guid storeId, VendorStoreRequest request, CancellationToken cancellationToken)
    {
        NoStore();
        var store = await onboarding.UpdateStoreAsync(UserId(), storeId, request, cancellationToken);
        return store is null
            ? Problem(statusCode: StatusCodes.Status404NotFound, title: "Store not found or cannot be updated")
            : Accepted(store);
    }

    private Guid UserId() => Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id)
        ? id : throw new InvalidOperationException("The vendor session has no valid user ID.");

    private void NoStore() => Response.Headers.CacheControl = "no-store";

    internal static IActionResult MapReviewResult(VendorReviewResult result) => result switch
    {
        VendorReviewResult.Success => new NoContentResult(),
        VendorReviewResult.NotFound => new NotFoundResult(),
        VendorReviewResult.InvalidState => new ObjectResult(new ProblemDetails
        {
            Status = StatusCodes.Status409Conflict, Title = "The request is invalid in the current state"
        }) { StatusCode = StatusCodes.Status409Conflict },
        VendorReviewResult.DocumentsIncomplete => new ObjectResult(new ProblemDetails
        {
            Status = StatusCodes.Status409Conflict, Title = "Required documents are missing or not verified"
        }) { StatusCode = StatusCodes.Status409Conflict },
        VendorReviewResult.Forbidden => new ForbidResult(),
        VendorReviewResult.InvalidReason => new ObjectResult(new ProblemDetails
        {
            Status = StatusCodes.Status400BadRequest, Title = "A review reason of at least 10 characters is required"
        }) { StatusCode = StatusCodes.Status400BadRequest },
        VendorReviewResult.AgreementUnavailable => new ObjectResult(new ProblemDetails
        {
            Status = StatusCodes.Status503ServiceUnavailable, Title = "Vendor agreements are unavailable"
        }) { StatusCode = StatusCodes.Status503ServiceUnavailable },
        VendorReviewResult.InvalidAgreement => new ObjectResult(new ProblemDetails
        {
            Status = StatusCodes.Status409Conflict, Title = "The current vendor agreement must be accepted"
        }) { StatusCode = StatusCodes.Status409Conflict },
        _ => throw new InvalidOperationException("Unknown vendor review result.")
    };
}
