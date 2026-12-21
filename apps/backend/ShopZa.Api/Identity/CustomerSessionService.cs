using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using ShopZa.Application.Identity;
using ShopZa.Infrastructure.Identity;

namespace ShopZa.Api.Identity;

public sealed class CustomerSessionService(
    UserManager<ShopZaUser> users,
    SignInManager<ShopZaUser> signIn,
    ILogger<CustomerSessionService> logger) : ICustomerSessionService
{
    public const string IssuanceScheme = "ShopZa.CustomerSessionIssuance";
    internal const string DeviceProperty = "ShopZa.Device";

    private static readonly ShopZaUser DummyUser = new();
    private static readonly string DummyHash = new PasswordHasher<ShopZaUser>()
        .HashPassword(DummyUser, Guid.NewGuid().ToString());

    public async Task<bool> SignInAsync(string email, string password)
    {
        var user = await users.FindByEmailAsync(email.Trim());
        if (user is null)
        {
            _ = users.PasswordHasher.VerifyHashedPassword(DummyUser, DummyHash, password);
            logger.LogWarning("Customer sign-in rejected");
            return false;
        }

        if (!await CustomerEligibility.IsEligibleAsync(users, user))
        {
            _ = users.PasswordHasher.VerifyHashedPassword(DummyUser, DummyHash, password);
            logger.LogWarning("Customer sign-in rejected");
            return false;
        }

        var result = await signIn.CheckPasswordSignInAsync(user, password, lockoutOnFailure: true);
        if (!result.Succeeded)
        {
            if (result.IsNotAllowed || result.IsLockedOut)
                _ = users.PasswordHasher.VerifyHashedPassword(DummyUser, DummyHash, password);
            logger.LogWarning("Customer sign-in rejected");
            return false;
        }

        await IssueAsync(user);
        logger.LogInformation("Customer session established for user {UserId}", user.Id);
        return true;
    }

    public async Task SignOutAsync()
    {
        var userId = users.GetUserId(signIn.Context.User);
        await signIn.SignOutAsync();
        logger.LogInformation("Customer session ended for user {UserId}", userId);
    }

    public async Task RenewAfterPasswordChangeAsync(Guid userId)
    {
        var user = await users.FindByIdAsync(userId.ToString());
        if (user is null || !await CustomerEligibility.IsEligibleAsync(users, user))
            throw new InvalidOperationException("The customer session could not be renewed.");
        await IssueAsync(user);
    }

    public async Task<bool> SignOutEverywhereAsync(Guid userId)
    {
        var user = await users.FindByIdAsync(userId.ToString());
        if (user is null || !await CustomerEligibility.IsEligibleAsync(users, user))
            return false;
        var result = await users.UpdateSecurityStampAsync(user);
        if (!result.Succeeded)
            throw new InvalidOperationException("Customer sessions could not be revoked.");
        logger.LogInformation("Customer {UserId} signed out on all devices", userId);
        return true;
    }

    private async Task IssueAsync(ShopZaUser user)
    {
        var principal = await signIn.CreateUserPrincipalAsync(user);
        CustomerClaims.RestrictRoles(principal);
        SessionCookieManager.SuppressPendingRefresh(signIn.Context);
        var properties = new AuthenticationProperties { IsPersistent = false };
        properties.Items[DeviceProperty] = DescribeDevice(signIn.Context.Request.Headers.UserAgent.ToString());
        await signIn.Context.SignInAsync(IssuanceScheme, principal, properties);
        signIn.Context.User = principal;
    }

    private static string DescribeDevice(string agent)
    {
        var browser = agent.Contains("Edg/", StringComparison.OrdinalIgnoreCase) ? "Edge" :
            agent.Contains("Firefox/", StringComparison.OrdinalIgnoreCase) ? "Firefox" :
            agent.Contains("Chrome/", StringComparison.OrdinalIgnoreCase) ? "Chrome" :
            agent.Contains("Safari/", StringComparison.OrdinalIgnoreCase) ? "Safari" : "Unknown browser";
        var system = agent.Contains("Android", StringComparison.OrdinalIgnoreCase) ? "Android" :
            agent.Contains("iPhone", StringComparison.OrdinalIgnoreCase) || agent.Contains("iPad", StringComparison.OrdinalIgnoreCase) ? "iOS" :
            agent.Contains("Windows", StringComparison.OrdinalIgnoreCase) ? "Windows" :
            agent.Contains("Macintosh", StringComparison.OrdinalIgnoreCase) ? "macOS" :
            agent.Contains("Linux", StringComparison.OrdinalIgnoreCase) ? "Linux" : "unknown device";
        return $"{browser} on {system}";
    }
}
