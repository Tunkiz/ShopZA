namespace ShopZa.Application.Inventory;

public sealed record StockReservationRequestLine(Guid InventoryItemId, int Quantity);

public sealed record StockReservationResult(
    StockReservationFailure? Failure,
    int ReservationCount = 0,
    bool AlreadyApplied = false);

public enum StockReservationFailure
{
    InvalidRequest,
    CheckoutNotFound,
    CheckoutExpired,
    CheckoutNotQuoted,
    InsufficientStock,
    ReservationConflict,
    ReservationExpired
}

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
