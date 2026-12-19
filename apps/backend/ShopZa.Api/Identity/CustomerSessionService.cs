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

        var roles = await users.GetRolesAsync(user);
        if (user.Status != "Active" || user.TwoFactorEnabled ||
            roles.Count != 1 || roles[0] != "Customer")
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

        SessionCookieManager.SuppressPendingRefresh(signIn.Context);
        signIn.AuthenticationScheme = IssuanceScheme;
        await signIn.SignInAsync(user, isPersistent: false);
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
        if (user is null || !await PasswordResetService.IsEligibleAsync(users, user))
            throw new InvalidOperationException("The customer session could not be renewed.");
        SessionCookieManager.SuppressPendingRefresh(signIn.Context);
        signIn.AuthenticationScheme = IssuanceScheme;
        await signIn.SignInAsync(user, isPersistent: false);
    }

    public async Task<bool> SignOutEverywhereAsync(Guid userId)
    {
        var user = await users.FindByIdAsync(userId.ToString());
        if (user is null || !await PasswordResetService.IsEligibleAsync(users, user))
            return false;
        var result = await users.UpdateSecurityStampAsync(user);
        if (!result.Succeeded)
            throw new InvalidOperationException("Customer sessions could not be revoked.");
        logger.LogInformation("Customer {UserId} signed out on all devices", userId);
        return true;
    }
}
