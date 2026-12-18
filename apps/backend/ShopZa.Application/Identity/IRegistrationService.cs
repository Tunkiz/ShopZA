using ShopZa.Contracts.Identity;

namespace ShopZa.Application.Identity;

public interface IRegistrationService
{
    Task<IReadOnlyList<string>> RegisterAsync(RegisterCustomerRequest request, CancellationToken cancellationToken);
    Task<int?> ResendVerificationAsync(string email, CancellationToken cancellationToken);
    Task<bool> VerifyEmailAsync(VerifyEmailRequest request);
}
