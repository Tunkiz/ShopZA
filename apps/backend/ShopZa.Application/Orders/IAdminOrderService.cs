using ShopZa.Contracts.Orders;

namespace ShopZa.Application.Orders;

public interface IAdminOrderService
{
    Task<AdminOrderPage?> ListAsync(Guid actorId, int page, int pageSize, string? status, string? payment,
        string? search, CancellationToken cancellationToken);
    Task<AdminOrderDetail?> GetAsync(Guid actorId, Guid id, CancellationToken cancellationToken);
}
