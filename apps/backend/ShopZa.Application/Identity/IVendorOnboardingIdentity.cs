namespace ShopZa.Application.Identity;

public interface IVendorOnboardingIdentity
{
    Task<(bool IsVendorApplicant, bool IsVendor, string Email)?> GetUserAsync(Guid userId);
    Task<bool?> PromoteApplicantToVendorAsync(Guid userId);
}
