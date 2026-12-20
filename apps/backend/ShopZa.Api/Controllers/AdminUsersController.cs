using System.Globalization;
using System.Security.Claims;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;
using ShopZa.Api.Identity;
using ShopZa.Application.Identity;
using ShopZa.Contracts.Identity;

namespace ShopZa.Api.Controllers;

[ApiController]
[Route("api/v1/admin/users")]
[EnableRateLimiting("admin-authentication")]
public sealed class AdminUsersController(
    IAdminUserManagementService management,
    AdminInvitationService invitations,
    IOptions<IdentityOptions> identityOptions) : ControllerBase
{
    [HttpGet]
    [Authorize(Policy = AdminAuthorizationPolicies.AdminAccess)]
    public async Task<IActionResult> List([FromQuery] int page = 1, CancellationToken cancellationToken = default)
    {
        Response.Headers.CacheControl = "no-store";
        if (page is < 1 or > 1000000)
            return Problem(statusCode: StatusCodes.Status400BadRequest, title: "Invalid page");
        if (!Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var actorId))
            return Problem(statusCode: StatusCodes.Status403Forbidden, title: "Access denied");
        var canManage = AdminAuthorizationPolicies.HasMfaRole(User, "SuperAdministrator");
        return Ok(await management.ListAsync(actorId, canManage, page, cancellationToken));
    }

    [HttpPost("invitations")]
    [Authorize(Policy = AdminAuthorizationPolicies.SuperAdminAccess)]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Invite(AdminInvitationRequest request, CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        var actor = Actor();
        if (actor is null) return Problem(statusCode: StatusCodes.Status403Forbidden, title: "Access denied");
        var result = await invitations.InviteAsync(actor.Value.Id, actor.Value.Stamp, actor.Value.Version,
            request, cancellationToken);
        return result switch
        {
            AdminInvitationResult.Success => Accepted(),
            AdminInvitationResult.Disabled => Problem(statusCode: StatusCodes.Status503ServiceUnavailable, title: "Administrator invitations are unavailable"),
            AdminInvitationResult.AccountAlreadyExists => Problem(statusCode: StatusCodes.Status409Conflict, title: "An account already uses this email address"),
            AdminInvitationResult.Conflict => Problem(statusCode: StatusCodes.Status409Conflict, title: "An invitation is already pending for this email address"),
            AdminInvitationResult.Forbidden => Problem(statusCode: StatusCodes.Status403Forbidden, title: "Access denied"),
            AdminInvitationResult.Invalid => Problem(statusCode: StatusCodes.Status400BadRequest, title: "Invalid invitation"),
            _ => throw new InvalidOperationException("Unknown administrator invitation result.")
        };
    }

    [HttpPost("{id:guid}/mfa-recovery")]
    [Authorize(Policy = AdminAuthorizationPolicies.SuperAdminAccess)]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RequestMfaRecovery(Guid id, AdminAccessChangeRequest request,
        CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        var actor = Actor();
        if (actor is null) return Problem(statusCode: StatusCodes.Status403Forbidden, title: "Access denied");
        var result = await invitations.RequestMfaRecoveryAsync(actor.Value.Id, actor.Value.Stamp,
            actor.Value.Version, id, request.Reason, cancellationToken);
        return result switch
        {
            AdminInvitationResult.Success => Accepted(),
            AdminInvitationResult.Disabled => Problem(statusCode: StatusCodes.Status503ServiceUnavailable, title: "Administrator recovery is unavailable"),
            AdminInvitationResult.Forbidden => Problem(statusCode: StatusCodes.Status403Forbidden, title: "Access denied"),
            AdminInvitationResult.NotFound => Problem(statusCode: StatusCodes.Status404NotFound, title: "Administrator not found"),
            AdminInvitationResult.SelfChange => Problem(statusCode: StatusCodes.Status409Conflict, title: "You cannot recover your own administrator account"),
            AdminInvitationResult.LastSuperAdministrator => Problem(statusCode: StatusCodes.Status409Conflict, title: "The last active SuperAdministrator cannot be locked out"),
            AdminInvitationResult.Invalid => Problem(statusCode: StatusCodes.Status400BadRequest, title: "A reason of at least 10 characters is required"),
            _ => throw new InvalidOperationException("Unknown administrator MFA recovery result.")
        };
    }

    [HttpPost("{id:guid}/disable")]
    [Authorize(Policy = AdminAuthorizationPolicies.SuperAdminAccess)]
    [ValidateAntiForgeryToken]
    public Task<IActionResult> Disable(Guid id, AdminAccessChangeRequest request, CancellationToken cancellationToken) =>
        ChangeAsync(id, request, true, cancellationToken);

    [HttpPost("{id:guid}/enable")]
    [Authorize(Policy = AdminAuthorizationPolicies.SuperAdminAccess)]
    [ValidateAntiForgeryToken]
    public Task<IActionResult> Enable(Guid id, AdminAccessChangeRequest request, CancellationToken cancellationToken) =>
        ChangeAsync(id, request, false, cancellationToken);

    [HttpPut("{id:guid}/role")]
    [Authorize(Policy = AdminAuthorizationPolicies.SuperAdminAccess)]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SetRole(Guid id, AdminRoleChangeRequest request, CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        var reason = request.Reason.Trim();
        if (request.Role is not ("Administrator" or "SuperAdministrator"))
            return Problem(statusCode: StatusCodes.Status400BadRequest, title: "Invalid administrator role");
        if (reason.Length < 10)
            return Problem(statusCode: StatusCodes.Status400BadRequest, title: "A reason of at least 10 characters is required");
        var stamp = User.FindFirstValue(identityOptions.Value.ClaimsIdentity.SecurityStampClaimType);
        if (!Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var actorId) ||
            !int.TryParse(User.FindFirstValue(AdminSessionValidator.AccessVersionClaim),
                NumberStyles.None, CultureInfo.InvariantCulture, out var version) || stamp is null)
            return Problem(statusCode: StatusCodes.Status403Forbidden, title: "Access denied");
        var result = await management.SetRoleAsync(actorId, stamp, version, id, request.Role, reason, cancellationToken);
        return result switch
        {
            AdminAccessChangeResult.Success => NoContent(),
            AdminAccessChangeResult.Forbidden => Problem(statusCode: StatusCodes.Status403Forbidden, title: "Access denied"),
            AdminAccessChangeResult.NotFound => Problem(statusCode: StatusCodes.Status404NotFound, title: "Administrator not found"),
            AdminAccessChangeResult.SelfChange => Problem(statusCode: StatusCodes.Status409Conflict, title: "You cannot change your own administrator role"),
            AdminAccessChangeResult.LastSuperAdministrator => Problem(statusCode: StatusCodes.Status409Conflict, title: "The last active SuperAdministrator cannot be demoted"),
            _ => throw new InvalidOperationException("Unknown administrator role result.")
        };
    }

    private async Task<IActionResult> ChangeAsync(Guid id, AdminAccessChangeRequest request, bool disabled,
        CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        var reason = request.Reason.Trim();
        if (reason.Length < 10)
            return Problem(statusCode: StatusCodes.Status400BadRequest, title: "A reason of at least 10 characters is required");
        var stamp = User.FindFirstValue(identityOptions.Value.ClaimsIdentity.SecurityStampClaimType);
        if (!Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var actorId) ||
            !int.TryParse(User.FindFirstValue(AdminSessionValidator.AccessVersionClaim),
                NumberStyles.None, CultureInfo.InvariantCulture, out var version) || stamp is null)
            return Problem(statusCode: StatusCodes.Status403Forbidden, title: "Access denied");
        var result = await management.SetDisabledAsync(actorId, stamp, version, id, disabled, reason, cancellationToken);
        return result switch
        {
            AdminAccessChangeResult.Success => NoContent(),
            AdminAccessChangeResult.Forbidden => Problem(statusCode: StatusCodes.Status403Forbidden, title: "Access denied"),
            AdminAccessChangeResult.NotFound => Problem(statusCode: StatusCodes.Status404NotFound, title: "Administrator not found"),
            AdminAccessChangeResult.SelfChange => Problem(statusCode: StatusCodes.Status409Conflict, title: "You cannot change your own administrator access"),
            AdminAccessChangeResult.LastSuperAdministrator => Problem(statusCode: StatusCodes.Status409Conflict, title: "The last active SuperAdministrator cannot be disabled"),
            _ => throw new InvalidOperationException("Unknown administrator access result.")
        };
    }

    private (Guid Id, string Stamp, int Version)? Actor()
    {
        var stamp = User.FindFirstValue(identityOptions.Value.ClaimsIdentity.SecurityStampClaimType);
        if (!Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var actorId) ||
            !int.TryParse(User.FindFirstValue(AdminSessionValidator.AccessVersionClaim),
                NumberStyles.None, CultureInfo.InvariantCulture, out var version) || stamp is null)
            return null;
        return (actorId, stamp, version);
    }
}
