using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using ShopZa.Infrastructure.Identity;

namespace ShopZa.Api.Identity;

public sealed class VendorAuthenticationService(
    UserManager<ShopZaUser> users,
    SignInManager<ShopZaUser> signIn,
    VendorMfaService mfa,
    VendorMfaSettings mfaSettings,
    ILogger<VendorAuthenticationService> logger)
{
    public const string SessionScheme = "ShopZa.VendorSession";
    public const string IssuanceScheme = "ShopZa.VendorSessionIssuance";
    public const string Policy = "VendorAccess";
    public const string PortalPolicy = "VendorPortalAccess";
    private static readonly ShopZaUser DummyUser = new();
    private static readonly string DummyHash = new PasswordHasher<ShopZaUser>()
        .HashPassword(DummyUser, Guid.NewGuid().ToString());

    public async Task<VendorSignInResult> SignInAsync(string email, string password, CancellationToken cancellationToken)
    {
        var user = await users.FindByEmailAsync(email.Trim());
        if (user is null || !await IsEligibleAsync(users, user))
        {
            _ = users.PasswordHasher.VerifyHashedPassword(DummyUser, DummyHash, password);
            logger.LogWarning("Vendor sign-in rejected");
            return VendorSignInResult.Invalid;
        }

        var result = await signIn.CheckPasswordSignInAsync(user, password, lockoutOnFailure: true);
        if (!result.Succeeded)
        {
            if (result.IsNotAllowed || result.IsLockedOut)
                _ = users.PasswordHasher.VerifyHashedPassword(DummyUser, DummyHash, password);
            logger.LogWarning("Vendor sign-in rejected");
            return VendorSignInResult.Invalid;
        }

        if (await mfa.IsEnrolledAsync(user.Id, cancellationToken))
        {
            if (!mfaSettings.Enabled) return VendorSignInResult.Unavailable;
            await mfa.CreateChallengeAsync(user, cancellationToken);
            return VendorSignInResult.Challenge;
        }
        if (mfaSettings.Required) return VendorSignInResult.Unavailable;
        await IssueSessionAsync(user, null);
        return VendorSignInResult.Success;
    }

    public async Task<bool> CompleteAsync(string code, CancellationToken cancellationToken)
    {
        if (!mfaSettings.Enabled) return false;
        var verified = await mfa.CompleteChallengeAsync(code, cancellationToken);
        if (verified is null) return false;
        await IssueSessionAsync(verified.Value.User, verified.Value.Generation);
        return true;
    }

    private async Task IssueSessionAsync(ShopZaUser user, Guid? generation)
    {
        var principal = await signIn.CreateUserPrincipalAsync(user);
        if (generation is not null)
        {
            if (principal.Identity is not ClaimsIdentity identity)
                throw new InvalidOperationException("The vendor identity could not be created.");
            identity.AddClaim(new Claim(VendorMfaService.AuthenticationClaim, generation.Value.ToString()));
        }
        SessionCookieManager.SuppressPendingRefresh(signIn.Context);
        await signIn.Context.SignInAsync(IssuanceScheme, principal, new AuthenticationProperties { IsPersistent = false });
        logger.LogInformation("Vendor session established for user {UserId}", user.Id);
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
        if (valid)
        {
            var mfa = context.HttpContext.RequestServices.GetRequiredService<VendorMfaService>();
            var mfaSettings = context.HttpContext.RequestServices.GetRequiredService<VendorMfaSettings>();
            var enrolled = await mfa.IsEnrolledAsync(user!.Id, context.HttpContext.RequestAborted);
            var generation = enrolled ? await mfa.GenerationAsync(user.Id, context.HttpContext.RequestAborted) : null;
            valid = enrolled
                ? mfaSettings.Enabled && generation is not null &&
                    principal!.HasClaim(VendorMfaService.AuthenticationClaim, generation.Value.ToString())
                : !mfaSettings.Required;
        }
        if (!valid)
        {
            context.RejectPrincipal();
            await context.HttpContext.SignOutAsync(SessionScheme);
        }
    }

    internal static async Task<bool> IsEligibleAsync(UserManager<ShopZaUser> users, ShopZaUser user)
    {
        if (user.Status != "Active" || !user.EmailConfirmed || user.TwoFactorEnabled)
            return false;
        var roles = await users.GetRolesAsync(user);
        return (roles.Contains("Vendor") || roles.Contains("VendorStaff") || roles.Contains("VendorApplicant")) &&
            !roles.Contains("Administrator") && !roles.Contains("SuperAdministrator");
    }
}

public enum VendorSignInResult { Invalid, Success, Challenge, Unavailable }
