using System.Security.Cryptography;
using System.Security.Claims;
using System.Text;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using ShopZa.Application.Identity;
using ShopZa.Contracts.Identity;
using ShopZa.Infrastructure.Identity;

namespace ShopZa.Api.Controllers;

[ApiController]
[Route("api/v1/auth")]
[EnableRateLimiting("authentication")]
public sealed class AuthenticationController(
    IRegistrationService registration,
    ICustomerSessionService sessions,
    IVendorRoleRequestService vendorRoleRequests,
    IAntiforgery antiforgery,
    AccountRateLimiter accountRateLimiter,
    VerificationGuessLimiter verificationGuessLimiter,
    VerificationResendLimiter verificationResendLimiter,
    ILookupNormalizer normalizer) : ControllerBase
{
    [HttpGet("antiforgery")]
    public IActionResult AntiforgeryToken()
    {
        Response.Headers.CacheControl = "no-store";
        return Ok(new { token = antiforgery.GetAndStoreTokens(HttpContext).RequestToken });
    }

    [HttpPost("resend-verification")]
    [ValidateAntiForgeryToken]
    [EndpointSummary("Request another email verification code")]
    [EndpointDescription("Requires X-CSRF-TOKEN. Returns 202 and Retry-After: 60 for any valid email address. " +
        "Requests for the same normalized email during its 60-second cooldown return 429 with Retry-After. " +
        "Pending delivery is coalesced and retried; additional shared and IP limits can also return 429.")]
    [ProducesResponseType(StatusCodes.Status202Accepted)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status429TooManyRequests)]
    public async Task<IActionResult> ResendVerification(ResendVerificationRequest request, CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        if (!await verificationResendLimiter.AcquireAsync(cancellationToken))
        {
            Response.Headers.RetryAfter = "60";
            return Problem(statusCode: StatusCodes.Status429TooManyRequests, title: "Too many requests");
        }

        var retryAfter = await registration.ResendVerificationAsync(request.Email, cancellationToken);
        if (retryAfter is not null)
        {
            Response.Headers.RetryAfter = retryAfter.Value.ToString(System.Globalization.CultureInfo.InvariantCulture);
            return Problem(statusCode: StatusCodes.Status429TooManyRequests, title: "Too many requests");
        }
        Response.Headers.RetryAfter = "60";
        return Accepted(new { message = "If verification is needed, instructions will be sent." });
    }

    [HttpPost("register")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Register(RegisterCustomerRequest request, CancellationToken cancellationToken)
    {
        var account = normalizer.NormalizeEmail(request.Email.Trim())
            ?? throw new InvalidOperationException("The email address could not be normalized.");
        using var lease = await accountRateLimiter.AcquireAsync(account, cancellationToken);
        if (!lease.IsAcquired)
            return Problem(statusCode: StatusCodes.Status429TooManyRequests, title: "Too many requests");

        var errors = await registration.RegisterAsync(request, cancellationToken);
        if (errors.Count != 0)
            return ValidationProblem(new ValidationProblemDetails(
                new Dictionary<string, string[]> { ["registration"] = errors.ToArray() }));

        return Accepted(new { message = "If registration can be completed, verification instructions will be sent." });
    }

    [HttpPost("verify-email")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> VerifyEmail(VerifyEmailRequest request, CancellationToken cancellationToken)
    {
        if (!await verificationGuessLimiter.AcquireAsync(cancellationToken))
            return Problem(statusCode: StatusCodes.Status429TooManyRequests, title: "Too many requests");
        if (NumericVerificationCodes.IsNumericCode(request.Token))
            return await registration.VerifyEmailAsync(request)
                ? NoContent()
                : Problem(statusCode: StatusCodes.Status400BadRequest, title: "Invalid or expired verification");

        var account = EmailVerificationCode.TryGetUserId(request.Token, out var tokenUserId)
            ? tokenUserId.ToString("N")
            : request.UserId?.ToString("N") ?? "invalid-verification";
        using var lease = await accountRateLimiter.AcquireAsync(account, cancellationToken);
        if (!lease.IsAcquired)
            return Problem(statusCode: StatusCodes.Status429TooManyRequests, title: "Too many requests");

        return await registration.VerifyEmailAsync(request)
            ? NoContent()
            : Problem(statusCode: StatusCodes.Status400BadRequest, title: "Invalid or expired verification");
    }

    [HttpPost("login")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Login(LoginRequest request, CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        var account = normalizer.NormalizeEmail(request.Email.Trim())
            ?? throw new InvalidOperationException("The email address could not be normalized.");
        using var lease = await accountRateLimiter.AcquireAsync(account, cancellationToken);
        if (!lease.IsAcquired)
            return Problem(statusCode: StatusCodes.Status429TooManyRequests, title: "Too many requests");

        return await sessions.SignInAsync(request.Email, request.Password)
            ? NoContent()
            : Problem(statusCode: StatusCodes.Status401Unauthorized, title: "Invalid email or password");
    }

    [HttpGet("session")]
    [Authorize]
    public IActionResult Session()
    {
        Response.Headers.CacheControl = "no-store";
        return NoContent();
    }

    [HttpPost("vendor-role-request")]
    [Authorize(Roles = "Customer")]
    [ValidateAntiForgeryToken]
    [EndpointSummary("Request a vendor account")]
    [EndpointDescription("Requires a verified customer session and X-CSRF-TOKEN. Records a pending request without granting vendor access.")]
    [ProducesResponseType(StatusCodes.Status202Accepted)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> RequestVendorRole(CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        if (!Guid.TryParse(User.FindFirstValue(System.Security.Claims.ClaimTypes.NameIdentifier), out var userId))
            return Problem(statusCode: StatusCodes.Status401Unauthorized, title: "Authentication required");
        return await vendorRoleRequests.RequestAsync(userId, cancellationToken)
            ? Accepted(new { message = "Your vendor account request has been recorded." })
            : Problem(statusCode: StatusCodes.Status403Forbidden, title: "Account is not eligible");
    }

    [HttpPost("logout")]
    [Authorize]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        await sessions.SignOutAsync();
        Response.Headers.CacheControl = "no-store";
        return NoContent();
    }
}

public sealed class AccountRateLimiter : IDisposable
{
    private readonly PartitionedRateLimiter<string> _limiter =
        PartitionedRateLimiter.Create<string, string>(account =>
            RateLimitPartition.GetFixedWindowLimiter(
                Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(account))),
                _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = 5,
                    Window = TimeSpan.FromMinutes(1),
                    QueueLimit = 0
                }));

    public ValueTask<RateLimitLease> AcquireAsync(string account, CancellationToken cancellationToken) =>
        _limiter.AcquireAsync(account, cancellationToken: cancellationToken);

    public void Dispose() => _limiter.Dispose();
}
