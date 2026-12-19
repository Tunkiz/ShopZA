using ShopZa.Contracts.Identity;

namespace ShopZa.Application.Identity;

public interface IVendorRegistrationService
{
    Task<IReadOnlyList<string>> RegisterAsync(RegisterVendorRequest request, VendorRegistrationPolicy policy, CancellationToken cancellationToken);
    Task ResendAsync(string email, CancellationToken cancellationToken);
    Task<bool> VerifyAsync(VerifyVendorEmailRequest request, CancellationToken cancellationToken);
}

public sealed record VendorRegistrationPolicy(
    Uri Origin, Uri TermsUrl, string TermsVersion, Uri PrivacyUrl, string PrivacyVersion,
    string ConsentText, string ConsentVersion, int VerificationLifetimeMinutes);
