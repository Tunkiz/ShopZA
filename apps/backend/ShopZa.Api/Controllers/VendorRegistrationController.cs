using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using ShopZa.Api.Identity;
using ShopZa.Application.Identity;
using ShopZa.Contracts.Identity;

namespace ShopZa.Api.Controllers;

[ApiController]
[Route("api/v1/vendors/registration")]
[EnableRateLimiting("authentication")]
public sealed class VendorRegistrationController(
    VendorRegistrationSettings settings,
    IVendorRegistrationService registration,
    AccountRateLimiter accountRateLimiter,
    ILookupNormalizer normalizer) : ControllerBase
{
    [HttpGet("options")]
    public IActionResult Options()
    {
        Response.Headers.CacheControl = "no-store";
        if (settings.Policy is not { } policy)
            return Problem(statusCode: StatusCodes.Status503ServiceUnavailable, title: "Vendor registration is unavailable");
        return Ok(new
        {
            termsUrl = policy.TermsUrl.AbsoluteUri, policy.TermsVersion,
            privacyUrl = policy.PrivacyUrl.AbsoluteUri, policy.PrivacyVersion,
            policy.ConsentText, policy.ConsentVersion
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Register(RegisterVendorRequest request, CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        if (settings.Policy is not { } policy)
            return Problem(statusCode: StatusCodes.Status503ServiceUnavailable, title: "Vendor registration is unavailable");
        if (!request.Accepted || request.TermsUrl != policy.TermsUrl.AbsoluteUri || request.TermsVersion != policy.TermsVersion ||
            request.PrivacyUrl != policy.PrivacyUrl.AbsoluteUri || request.PrivacyVersion != policy.PrivacyVersion ||
            request.ConsentText != policy.ConsentText || request.ConsentVersion != policy.ConsentVersion)
            return Problem(statusCode: StatusCodes.Status409Conflict, title: "Review and accept the current registration terms");
        var account = normalizer.NormalizeEmail(request.Email.Trim())
            ?? throw new InvalidOperationException("The email address could not be normalized.");
        using var lease = await accountRateLimiter.AcquireAsync($"vendor-registration:{account}", cancellationToken);
        if (!lease.IsAcquired)
            return Problem(statusCode: StatusCodes.Status429TooManyRequests, title: "Too many requests");
        var errors = await registration.RegisterAsync(request, policy, cancellationToken);
        if (errors.Count != 0)
            return ValidationProblem(new ValidationProblemDetails(
                new Dictionary<string, string[]> { ["registration"] = errors.ToArray() }));
        return Accepted(new { message = "If registration can be completed, verification instructions will be sent." });
    }

    [HttpPost("resend")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Resend(ResendVerificationRequest request, CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        if (settings.Policy is null)
            return Problem(statusCode: StatusCodes.Status503ServiceUnavailable, title: "Vendor registration is unavailable");
        var account = normalizer.NormalizeEmail(request.Email.Trim())
            ?? throw new InvalidOperationException("The email address could not be normalized.");
        using var lease = await accountRateLimiter.AcquireAsync($"vendor-registration:{account}", cancellationToken);
        if (!lease.IsAcquired)
            return Problem(statusCode: StatusCodes.Status429TooManyRequests, title: "Too many requests");
        await registration.ResendAsync(request.Email, cancellationToken);
        return Accepted(new { message = "If registration can be completed, verification instructions will be sent." });
    }

    [HttpPost("verify")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Verify(VerifyVendorEmailRequest request, CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        if (settings.Policy is null)
            return Problem(statusCode: StatusCodes.Status503ServiceUnavailable, title: "Vendor registration is unavailable");
        using var lease = await accountRateLimiter.AcquireAsync($"vendor-verification:{request.UserId}", cancellationToken);
        if (!lease.IsAcquired)
            return Problem(statusCode: StatusCodes.Status429TooManyRequests, title: "Too many requests");
        return await registration.VerifyAsync(request, cancellationToken)
            ? NoContent()
            : Problem(statusCode: StatusCodes.Status400BadRequest, title: "Invalid or expired verification");
    }
}
