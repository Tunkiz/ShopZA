namespace ShopZa.Application.Deliveries;

public enum VerifiedDeliveryUpdate
{
    CourierCollected,
    OutForDelivery,
    Delivered,
    DeliveryFailed
}

public enum DeliveryStatusFailure
{
    InvalidRequest,
    NotFound,
    InvalidState
}

public sealed record DeliveryStatusResult(DeliveryStatusFailure? Failure);

public interface IDeliveryStatusService
{
    Task<DeliveryStatusResult> ApplyVerifiedUpdateAsync(
        Guid vendorOrderId, VerifiedDeliveryUpdate update, CancellationToken cancellationToken);
}
