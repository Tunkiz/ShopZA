using ShopZa.Contracts.Inventory;

namespace ShopZa.Application.Inventory;

public sealed record StockReservationPolicy(TimeSpan Lifetime);

public interface IStockReservationService
{
    Task<StockReservationResult> ReserveAsync(
        Guid checkoutSessionId,
        Guid customerId,
        IReadOnlyCollection<StockReservationRequestLine> lines,
        CancellationToken cancellationToken);

    Task<StockReservationResult> ReleaseAsync(Guid checkoutSessionId, CancellationToken cancellationToken);

    Task<StockReservationResult> ConvertAsync(
        Guid checkoutSessionId,
        Guid orderId,
        CancellationToken cancellationToken);

    Task<int> ReleaseExpiredAsync(CancellationToken cancellationToken);
}
