using Microsoft.AspNetCore.Identity;

namespace ShopZa.Infrastructure.Identity;

public static class CustomerEligibility
{
    public static async Task<bool> IsEligibleAsync(UserManager<ShopZaUser> users, ShopZaUser user)
    {
        if (!user.EmailConfirmed || user.Status != "Active" || user.TwoFactorEnabled)
            return false;
        var roles = await users.GetRolesAsync(user);
        return roles.Contains("Customer") &&
            roles.All(role => role is "Customer" or "Vendor" or "VendorStaff" or "VendorApplicant");
    }
}
