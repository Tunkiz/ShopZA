using ShopZa.Contracts.Vendors;

namespace ShopZa.Application.Vendors;

public sealed record VendorOrderListResult(
    VendorOrderPageResponse? Orders, VendorOrderFailure? Failure);

public sealed record VendorOrderActionResult(VendorOrderFailure? Failure);

public enum VendorOrderFailure
{
    InvalidRequest,
    InvalidReason,
    NotFound,
    InvalidState
}

public interface IVendorOrderService
{
    Task<VendorOrderListResult> ListAsync(
        Guid userId, string? status, int page, int pageSize, CancellationToken cancellationToken);

    Task<VendorOrderDetailResponse?> GetAsync(
        Guid userId, Guid vendorOrderId, CancellationToken cancellationToken);

    Task<VendorOrderActionResult> AcceptAsync(
        Guid userId, Guid vendorOrderId, CancellationToken cancellationToken);

    Task<VendorOrderActionResult> RejectAsync(
        Guid userId, Guid vendorOrderId, string? reason, CancellationToken cancellationToken);

    Task<VendorOrderActionResult> StartPreparingAsync(
        Guid userId, Guid vendorOrderId, CancellationToken cancellationToken);

    Task<VendorOrderActionResult> MarkReadyAsync(
        Guid userId, Guid vendorOrderId, CancellationToken cancellationToken);

    Task<VendorOrderActionResult> MarkCollectedAsync(
        Guid userId, Guid vendorOrderId, CancellationToken cancellationToken);

    Task<VendorOrderActionResult> CancelAsync(
        Guid userId, Guid vendorOrderId, string? reason, CancellationToken cancellationToken);
}
