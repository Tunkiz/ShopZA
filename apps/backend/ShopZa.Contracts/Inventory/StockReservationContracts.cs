namespace ShopZa.Contracts.Inventory;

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
