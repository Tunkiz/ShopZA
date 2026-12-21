using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using ShopZa.Api.Identity;
using ShopZa.Contracts.Identity;

namespace ShopZa.Api.Controllers;

[ApiController]
[Route("api/v1/admin/auth")]
[EnableRateLimiting("admin-authentication")]
public sealed class AdminAuthenticationController(
    AdminAuthenticationService authentication,
    AdminAuthenticationSettings settings,
    AccountRateLimiter accountRateLimiter,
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
        if (!settings.Enabled)
            return Problem(statusCode: StatusCodes.Status503ServiceUnavailable, title: "Administrator sign-in is unavailable");
        using var lease = await accountRateLimiter.AcquireAsync($"admin:{request.Email.Trim().ToUpperInvariant()}", cancellationToken);
        if (!lease.IsAcquired)
            return Problem(statusCode: StatusCodes.Status429TooManyRequests, title: "Too many requests");
        return await authentication.BeginAsync(request.Email, request.Password, cancellationToken)
            ? NoContent()
            : Problem(statusCode: StatusCodes.Status401Unauthorized, title: "Invalid email or password");
    }

    [HttpPost("verify")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Verify(AdminMfaRequest request, CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        if (!settings.Enabled)
            return Problem(statusCode: StatusCodes.Status503ServiceUnavailable, title: "Administrator sign-in is unavailable");
        return await authentication.CompleteAsync(request.Code, cancellationToken)
            ? NoContent()
            : Problem(statusCode: StatusCodes.Status401Unauthorized, title: "Invalid or expired authentication code");
    }

    [HttpPost("invitation/enrollment")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> BeginInvitationEnrollment(
        AdminInvitationEnrollmentRequest request, AdminInvitationService invitations, CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        var result = await invitations.BeginEnrollmentAsync(request, cancellationToken);
        return result is null
            ? Problem(statusCode: StatusCodes.Status400BadRequest, title: "Invitation is invalid or expired")
            : Ok(new { email = result.Email, role = result.Role, authenticatorKey = result.AuthenticatorKey });
    }

    [HttpPost("invitation/confirm")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ConfirmInvitationEnrollment(
        AdminInvitationConfirmationRequest request, AdminInvitationService invitations, CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        var recoveryCodes = await invitations.CompleteEnrollmentAsync(request, cancellationToken);
        return recoveryCodes is null
            ? Problem(statusCode: StatusCodes.Status400BadRequest, title: "Invitation or authenticator code is invalid")
            : Ok(new { recoveryCodes });
    }

    [HttpGet("session")]
    [Authorize(Policy = AdminAuthorizationPolicies.AdminAccess)]
    public IActionResult Session()
    {
        Response.Headers.CacheControl = "no-store";
        return NoContent();
    }

    [HttpPost("logout")]
    [Authorize(Policy = AdminAuthorizationPolicies.AdminAccess)]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        Response.Headers.CacheControl = "no-store";
        await authentication.SignOutAsync();
        return NoContent();
    }
}
