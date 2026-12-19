using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ShopZa.Application.Identity;
using ShopZa.Contracts.Identity;

namespace ShopZa.Api.Controllers;

[ApiController]
[Route("api/v1/customers/profile")]
[Authorize(Roles = "Customer")]
public sealed class CustomerProfileController(ICustomerProfileService profiles) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Get(CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        if (!Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var userId))
            return Problem(statusCode: StatusCodes.Status401Unauthorized, title: "Authentication required");
        var profile = await profiles.GetAsync(userId, cancellationToken);
        return profile is null ? Problem(statusCode: StatusCodes.Status403Forbidden, title: "Access denied") : Ok(profile);
    }

    [HttpPut]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Update(UpdateCustomerProfileRequest request, CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        if (!Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var userId))
            return Problem(statusCode: StatusCodes.Status401Unauthorized, title: "Authentication required");
        return await profiles.UpdateAsync(userId, request, cancellationToken)
            ? NoContent() : Problem(statusCode: StatusCodes.Status403Forbidden, title: "Access denied");
    }
}
