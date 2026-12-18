using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using ShopZa.Infrastructure.Identity;

namespace ShopZa.Api.Identity;

public static class AdminSessionValidator
{
    public const string AbsoluteExpiryKey = "ShopZa.AdminAbsoluteExpiry";
    public const string AccessVersionClaim = "shopza_admin_version";

    public static async Task ValidateAsync(CookieValidatePrincipalContext context)
    {
        var principal = context.Principal;
        var users = context.HttpContext.RequestServices.GetRequiredService<UserManager<ShopZaUser>>();
        var settings = context.HttpContext.RequestServices.GetRequiredService<AdminAuthenticationSettings>();
        var user = principal is null ? null : await users.GetUserAsync(principal);
        context.Properties.Items.TryGetValue(AbsoluteExpiryKey, out var expiry);
        var isValid = settings.Enabled && user is not null && user.Status == "Active" && !user.AdminAccessDisabled &&
            user.EmailConfirmed && user.TwoFactorEnabled &&
            DateTimeOffset.TryParseExact(expiry, "O", System.Globalization.CultureInfo.InvariantCulture,
                System.Globalization.DateTimeStyles.None, out var absoluteExpiry) &&
            absoluteExpiry > DateTimeOffset.UtcNow &&
            AdminAuthorizationPolicies.HasMfaRole(principal!, "Administrator", "SuperAdministrator") &&
            principal!.FindFirstValue(AccessVersionClaim) ==
                user.AdminAccessVersion.ToString(System.Globalization.CultureInfo.InvariantCulture) &&
            principal!.FindFirstValue(users.Options.ClaimsIdentity.SecurityStampClaimType) == await users.GetSecurityStampAsync(user);

        if (isValid)
        {
            var actualRoles = await users.GetRolesAsync(user!);
            var claims = principal!.FindAll(users.Options.ClaimsIdentity.RoleClaimType).Select(claim => claim.Value);
            isValid = actualRoles.OrderBy(role => role, StringComparer.Ordinal)
                .SequenceEqual(claims.OrderBy(role => role, StringComparer.Ordinal));
        }

        if (!isValid)
        {
            context.RejectPrincipal();
            await context.HttpContext.SignOutAsync(AdminAuthenticationService.SessionScheme);
        }
    }
}
