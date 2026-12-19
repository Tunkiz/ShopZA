using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using ShopZa.Api.Identity;
using ShopZa.Application.Identity;
using ShopZa.Contracts.Identity;

namespace ShopZa.Api.Controllers;

[ApiController]
[Route("api/v1/vendors/auth")]
[EnableRateLimiting("authentication")]
public sealed class VendorAuthenticationController(
    VendorAuthenticationService authentication,
    VendorAuthenticationSettings settings,
    VendorPasswordResetSettings passwordResetSettings,
    IPasswordResetService passwordReset,
    AccountRateLimiter accountRateLimiter,
    ILookupNormalizer normalizer,
    IAntiforgery antiforgery) : ControllerBase
{
    [HttpGet("antiforgery")]
    public IActionResult AntiforgeryToken()
    {
        Response.Headers.CacheControl = "no-store";
        return Ok(new { token = antiforgery.GetAndStoreTokens(HttpContext).RequestToken });
    }

    [HttpPost("login")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Login(LoginRequest request, CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        if (!settings.PasswordOnlyEnabled)
            return Problem(statusCode: StatusCodes.Status503ServiceUnavailable, title: "Vendor sign-in is unavailable");
        var account = normalizer.NormalizeEmail(request.Email.Trim())
            ?? throw new InvalidOperationException("The email address could not be normalized.");
        using var lease = await accountRateLimiter.AcquireAsync($"vendor:{account}", cancellationToken);
        if (!lease.IsAcquired)
            return Problem(statusCode: StatusCodes.Status429TooManyRequests, title: "Too many requests");
        return await authentication.SignInAsync(request.Email, request.Password)
            ? NoContent()
            : Problem(statusCode: StatusCodes.Status401Unauthorized, title: "Invalid email or password");
    }

    [HttpPost("forgot-password")]
    [ValidateAntiForgeryToken]
    [EndpointSummary("Request a vendor password reset link")]
    [EndpointDescription("Requires X-CSRF-TOKEN. Returns the same 202 response for any valid email when vendor recovery is enabled.")]
    public async Task<IActionResult> ForgotPassword(ForgotPasswordRequest request, CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        if (!settings.PasswordOnlyEnabled || !passwordResetSettings.Enabled)
            return Problem(statusCode: StatusCodes.Status503ServiceUnavailable, title: "Vendor password recovery is unavailable");
        var email = normalizer.NormalizeEmail(request.Email.Trim())
            ?? throw new InvalidOperationException("The email address could not be normalized.");
        using var lease = await accountRateLimiter.AcquireAsync($"password-reset:{email}", cancellationToken);
        if (!lease.IsAcquired)
            return Problem(statusCode: StatusCodes.Status429TooManyRequests, title: "Too many requests");
        await passwordReset.RequestVendorAsync(request.Email, cancellationToken);
        return Accepted(new { message = "If the account is eligible, reset instructions will be sent." });
    }

    [HttpPost("reset-password")]
    [ValidateAntiForgeryToken]
    [EndpointSummary("Reset a vendor password")]
    [EndpointDescription("Requires X-CSRF-TOKEN and an unexpired, unused reset link. Existing sessions are invalidated.")]
    public async Task<IActionResult> ResetPassword(ResetPasswordRequest request, CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        if (!settings.PasswordOnlyEnabled || !passwordResetSettings.Enabled)
            return Problem(statusCode: StatusCodes.Status503ServiceUnavailable, title: "Vendor password recovery is unavailable");
        using var lease = await accountRateLimiter.AcquireAsync($"password-reset-token:{request.UserId}", cancellationToken);
        if (!lease.IsAcquired)
            return Problem(statusCode: StatusCodes.Status429TooManyRequests, title: "Too many requests");
        var result = await passwordReset.ResetVendorAsync(request, cancellationToken);
        return result switch
        {
            PasswordResetResult.Success => NoContent(),
            PasswordResetResult.InvalidPassword => Problem(statusCode: StatusCodes.Status422UnprocessableEntity, title: "Password does not meet requirements"),
            PasswordResetResult.InvalidLink => Problem(statusCode: StatusCodes.Status400BadRequest, title: "Invalid or expired reset link"),
            _ => throw new InvalidOperationException("Unknown password reset result.")
        };
    }

    [HttpGet("session")]
    [Authorize(Policy = VendorAuthenticationService.Policy)]
    public IActionResult Session()
    {
        Response.Headers.CacheControl = "no-store";
        return NoContent();
    }

    [HttpPost("logout")]
    [Authorize(Policy = VendorAuthenticationService.Policy)]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        Response.Headers.CacheControl = "no-store";
        await HttpContext.SignOutAsync(VendorAuthenticationService.SessionScheme);
        return NoContent();
    }
}
