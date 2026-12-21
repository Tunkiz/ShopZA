using Microsoft.AspNetCore.Identity;
using ShopZa.Application.Identity;

namespace ShopZa.Infrastructure.Identity;

public sealed class VendorOnboardingIdentity(UserManager<ShopZaUser> users) : IVendorOnboardingIdentity
{
    public async Task<(bool IsVendorApplicant, bool IsVendor, string Email)?> GetUserAsync(Guid userId)
    {
        var user = await users.FindByIdAsync(userId.ToString());
        if (user is null) return null;
        return (
            await users.IsInRoleAsync(user, "VendorApplicant"),
            await users.IsInRoleAsync(user, "Vendor"),
            user.Email ?? string.Empty);
    }

    public async Task<bool?> PromoteApplicantToVendorAsync(Guid userId)
    {
        var user = await users.FindByIdAsync(userId.ToString());
        if (user is null) return null;
        if (await users.IsInRoleAsync(user, "VendorApplicant") &&
            !(await users.RemoveFromRoleAsync(user, "VendorApplicant")).Succeeded)
            return false;
        if (!await users.IsInRoleAsync(user, "Vendor") &&
            !(await users.AddToRoleAsync(user, "Vendor")).Succeeded)
            return false;
        return true;
    }
}
