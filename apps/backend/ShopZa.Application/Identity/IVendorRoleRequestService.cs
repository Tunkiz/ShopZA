namespace ShopZa.Application.Identity;

public interface IVendorRoleRequestService
{
    Task<bool> RequestAsync(Guid userId, CancellationToken cancellationToken);
}
