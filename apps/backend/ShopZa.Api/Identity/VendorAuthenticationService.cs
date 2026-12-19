using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using ShopZa.Infrastructure.Identity;

namespace ShopZa.Api.Identity;

public sealed class VendorAuthenticationService(
    UserManager<ShopZaUser> users,
    SignInManager<ShopZaUser> signIn,
    ILogger<VendorAuthenticationService> logger)
{
    public const string SessionScheme = "ShopZa.VendorSession";
    public const string IssuanceScheme = "ShopZa.VendorSessionIssuance";
    public const string Policy = "VendorAccess";
    private static readonly ShopZaUser DummyUser = new();
    private static readonly string DummyHash = new PasswordHasher<ShopZaUser>()
        .HashPassword(DummyUser, Guid.NewGuid().ToString());

    public async Task<bool> SignInAsync(string email, string password)
    {
        var user = await users.FindByEmailAsync(email.Trim());
        if (user is null || !await IsEligibleAsync(users, user))
        {
            _ = users.PasswordHasher.VerifyHashedPassword(DummyUser, DummyHash, password);
            logger.LogWarning("Vendor sign-in rejected");
            return false;
        }

        var result = await signIn.CheckPasswordSignInAsync(user, password, lockoutOnFailure: true);
        if (!result.Succeeded)
        {
            if (result.IsNotAllowed || result.IsLockedOut)
                _ = users.PasswordHasher.VerifyHashedPassword(DummyUser, DummyHash, password);
            logger.LogWarning("Vendor sign-in rejected");
            return false;
        }

        var principal = await signIn.CreateUserPrincipalAsync(user);
        SessionCookieManager.SuppressPendingRefresh(signIn.Context);
        await signIn.Context.SignInAsync(IssuanceScheme, principal, new AuthenticationProperties { IsPersistent = false });
        logger.LogInformation("Vendor session established for user {UserId}", user.Id);
        return true;
    }

    public static async Task ValidateAsync(CookieValidatePrincipalContext context)
    {
        var settings = context.HttpContext.RequestServices.GetRequiredService<VendorAuthenticationSettings>();
        var users = context.HttpContext.RequestServices.GetRequiredService<UserManager<ShopZaUser>>();
        var principal = context.Principal;
        var user = principal is null ? null : await users.GetUserAsync(principal);
        var stamp = principal?.FindFirstValue(users.Options.ClaimsIdentity.SecurityStampClaimType);
        var valid = settings.PasswordOnlyEnabled && user is not null && stamp is not null &&
            await IsEligibleAsync(users, user) &&
            stamp == await users.GetSecurityStampAsync(user);
        if (valid)
        {
            var actualRoles = await users.GetRolesAsync(user!);
            var claims = principal!.FindAll(users.Options.ClaimsIdentity.RoleClaimType).Select(claim => claim.Value);
            valid = actualRoles.OrderBy(role => role, StringComparer.Ordinal)
                .SequenceEqual(claims.OrderBy(role => role, StringComparer.Ordinal));
        }
        if (!valid)
        {
            context.RejectPrincipal();
            await context.HttpContext.SignOutAsync(SessionScheme);
        }
    }

    private static async Task<bool> IsEligibleAsync(UserManager<ShopZaUser> users, ShopZaUser user)
    {
        if (user.Status != "Active" || !user.EmailConfirmed || user.TwoFactorEnabled)
            return false;
        var roles = await users.GetRolesAsync(user);
        return (roles.Contains("Vendor") || roles.Contains("VendorStaff")) &&
            !roles.Contains("Administrator") && !roles.Contains("SuperAdministrator");
    }
}
