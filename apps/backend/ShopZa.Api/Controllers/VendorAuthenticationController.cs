using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using ShopZa.Api.Identity;
using ShopZa.Contracts.Identity;

namespace ShopZa.Api.Controllers;

[ApiController]
[Route("api/v1/vendors/auth")]
[EnableRateLimiting("authentication")]
public sealed class VendorAuthenticationController(
    VendorAuthenticationService authentication,
    VendorAuthenticationSettings settings,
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
