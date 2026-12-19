using ShopZa.Contracts.Identity;

namespace ShopZa.Application.Identity;

public interface ICustomerProfileService
{
    Task<CustomerProfile?> GetAsync(Guid userId, CancellationToken cancellationToken);
    Task<bool> UpdateAsync(Guid userId, UpdateCustomerProfileRequest request, CancellationToken cancellationToken);
}
