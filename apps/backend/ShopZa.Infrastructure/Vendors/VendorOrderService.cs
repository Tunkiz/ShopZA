using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using ShopZa.Application.Vendors;
using ShopZa.Contracts.Vendors;
using ShopZa.Infrastructure.Persistence;

namespace ShopZa.Infrastructure.Vendors;

public sealed class VendorOrderService(
    ShopZaDbContext db,
    TimeProvider timeProvider) : IVendorOrderService
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private static readonly string[] VendorVisibleStatuses =
    [
        "PendingPayment", "PaymentFailed", "AwaitingVendorAcceptance", "Accepted", "Preparing",
        "ReadyForCollection", "Collected", "OutForDelivery", "Delivered", "DeliveryFailed",
        "Rejected", "Cancelled", "RefundPending", "Refunded"
    ];

    public async Task<VendorOrderListResult> ListAsync(
        Guid userId, string? status, int page, int pageSize, CancellationToken cancellationToken)
    {
        var normalizedStatus = string.IsNullOrWhiteSpace(status) ? null : status.Trim();
        var offset = ((long)page - 1) * pageSize;
        if (userId == Guid.Empty || page < 1 || pageSize is < 1 or > 100 ||
            offset > int.MaxValue ||
            normalizedStatus is not null &&
            !VendorVisibleStatuses.Contains(normalizedStatus, StringComparer.Ordinal))
            return new VendorOrderListResult(null, VendorOrderFailure.InvalidRequest);

        var vendorIds = ApprovedVendorIds(userId);
        var query =
            from vendorOrder in db.VendorOrders.AsNoTracking()
            join order in db.Orders.AsNoTracking() on vendorOrder.OrderId equals order.Id
            join store in db.Stores.AsNoTracking() on vendorOrder.StoreId equals store.Id
            where vendorIds.Contains(vendorOrder.VendorId) &&
                (normalizedStatus == null || vendorOrder.Status == normalizedStatus)
            orderby vendorOrder.CreatedAt descending, vendorOrder.Id
            select new VendorOrderSummaryResponse(
                vendorOrder.Id,
                vendorOrder.VendorOrderNumber,
                order.OrderNumber,
                store.Id,
                store.Name,
                vendorOrder.DeliveryMethod,
                vendorOrder.Status,
                vendorOrder.Subtotal,
                vendorOrder.DeliveryFee,
                vendorOrder.CreatedAt,
                vendorOrder.AcceptanceDeadline,
                db.OrderItems.Count(item => item.VendorOrderId == vendorOrder.Id));

        var totalCount = await query.CountAsync(cancellationToken);
        var items = await query.Skip((int)offset)
            .Take(pageSize)
            .ToListAsync(cancellationToken);
        return new VendorOrderListResult(
            new VendorOrderPageResponse(items, page, pageSize, totalCount), null);
    }

    public async Task<VendorOrderDetailResponse?> GetAsync(
        Guid userId, Guid vendorOrderId, CancellationToken cancellationToken)
    {
        if (userId == Guid.Empty || vendorOrderId == Guid.Empty)
            return null;

        var vendorIds = ApprovedVendorIds(userId);
        var summary = await (
            from vendorOrder in db.VendorOrders.AsNoTracking()
            join order in db.Orders.AsNoTracking() on vendorOrder.OrderId equals order.Id
            join store in db.Stores.AsNoTracking() on vendorOrder.StoreId equals store.Id
            where vendorOrder.Id == vendorOrderId && vendorIds.Contains(vendorOrder.VendorId)
            select new VendorOrderSummaryResponse(
                vendorOrder.Id,
                vendorOrder.VendorOrderNumber,
                order.OrderNumber,
                store.Id,
                store.Name,
                vendorOrder.DeliveryMethod,
                vendorOrder.Status,
                vendorOrder.Subtotal,
                vendorOrder.DeliveryFee,
                vendorOrder.CreatedAt,
                vendorOrder.AcceptanceDeadline,
                db.OrderItems.Count(item => item.VendorOrderId == vendorOrder.Id)))
            .SingleOrDefaultAsync(cancellationToken);
        if (summary is null)
            return null;

        var items = await db.OrderItems.AsNoTracking()
            .Where(item => item.VendorOrderId == vendorOrderId)
            .OrderBy(item => item.Id)
            .Select(item => new VendorOrderItemResponse(
                item.ProductNameSnapshot,
                item.SkuSnapshot,
                item.Quantity,
                item.UnitPrice,
                item.LineTotal,
                item.VariantSnapshot))
            .ToListAsync(cancellationToken);
        var history = await db.OrderStatusHistory.AsNoTracking()
            .Where(item => item.VendorOrderId == vendorOrderId)
            .OrderBy(item => item.CreatedAt)
            .Select(item => new VendorOrderHistoryResponse(
                item.PreviousStatus, item.NewStatus, item.Reason, item.CreatedAt))
            .ToListAsync(cancellationToken);

        return new VendorOrderDetailResponse(
            summary.VendorOrderId,
            summary.VendorOrderNumber,
            summary.OrderNumber,
            summary.StoreId,
            summary.StoreName,
            summary.DeliveryMethod,
            summary.Status,
            summary.Subtotal,
            summary.DeliveryFee,
            summary.CreatedAt,
            summary.AcceptanceDeadline,
            items,
            history);
    }

    public Task<VendorOrderActionResult> AcceptAsync(
        Guid userId, Guid vendorOrderId, CancellationToken cancellationToken) =>
        TransitionAsync(userId, vendorOrderId, "Accepted", ["AwaitingVendorAcceptance"],
            null, false, cancellationToken);

    public Task<VendorOrderActionResult> RejectAsync(
        Guid userId, Guid vendorOrderId, string? reason, CancellationToken cancellationToken) =>
        TransitionAsync(userId, vendorOrderId, "Rejected", ["AwaitingVendorAcceptance"],
            reason, false, cancellationToken);

    public Task<VendorOrderActionResult> StartPreparingAsync(
        Guid userId, Guid vendorOrderId, CancellationToken cancellationToken) =>
        TransitionAsync(userId, vendorOrderId, "Preparing", ["Accepted"],
            null, false, cancellationToken);

    public Task<VendorOrderActionResult> MarkReadyAsync(
        Guid userId, Guid vendorOrderId, CancellationToken cancellationToken) =>
        TransitionAsync(userId, vendorOrderId, "ReadyForCollection", ["Preparing"],
            null, false, cancellationToken);

    public Task<VendorOrderActionResult> MarkCollectedAsync(
        Guid userId, Guid vendorOrderId, CancellationToken cancellationToken) =>
        TransitionAsync(userId, vendorOrderId, "Collected", ["ReadyForCollection"],
            null, true, cancellationToken);

    public Task<VendorOrderActionResult> CancelAsync(
        Guid userId, Guid vendorOrderId, string? reason, CancellationToken cancellationToken) =>
        TransitionAsync(userId, vendorOrderId, "Cancelled", ["Accepted", "Preparing"],
            reason, false, cancellationToken);

    private async Task<VendorOrderActionResult> TransitionAsync(
        Guid userId,
        Guid vendorOrderId,
        string newStatus,
        string[] allowedStatuses,
        string? reason,
        bool collectionOnly,
        CancellationToken cancellationToken)
    {
        var cleanReason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim();
        if (userId == Guid.Empty || vendorOrderId == Guid.Empty)
            return new VendorOrderActionResult(VendorOrderFailure.InvalidRequest);
        if ((newStatus is "Rejected" or "Cancelled") &&
            (cleanReason is null || cleanReason.Length < 10 ||
                cleanReason.Length > 500 || cleanReason.Any(char.IsControl)))
            return new VendorOrderActionResult(VendorOrderFailure.InvalidReason);

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var vendorOrder = await db.VendorOrders.FromSqlInterpolated($"""
            SELECT vendorOrder.* FROM orders."VendorOrders" AS vendorOrder
            WHERE vendorOrder."Id" = {vendorOrderId}
                AND EXISTS (
                    SELECT 1 FROM vendors."VendorUsers" AS member
                    JOIN vendors."Vendors" AS vendor ON vendor."Id" = member."VendorId"
                    WHERE member."VendorId" = vendorOrder."VendorId"
                        AND member."UserId" = {userId}
                        AND member."Status" = 'Active'
                        AND vendor."Status" = 'Approved')
            FOR UPDATE OF vendorOrder
            """).SingleOrDefaultAsync(cancellationToken);
        if (vendorOrder is null)
            return new VendorOrderActionResult(VendorOrderFailure.NotFound);
        if (!allowedStatuses.Contains(vendorOrder.Status, StringComparer.Ordinal) ||
            collectionOnly && vendorOrder.DeliveryMethod != "StoreCollection")
            return new VendorOrderActionResult(VendorOrderFailure.InvalidState);

        var now = timeProvider.GetUtcNow();
        if (newStatus == "Accepted" &&
            vendorOrder.AcceptanceDeadline is { } deadline && deadline <= now)
            return new VendorOrderActionResult(VendorOrderFailure.InvalidState);

        var previousStatus = vendorOrder.Status;
        vendorOrder.Status = newStatus;
        vendorOrder.UpdatedAt = now;
        db.OrderStatusHistory.Add(new OrderStatusHistory
        {
            Id = Guid.CreateVersion7(),
            VendorOrderId = vendorOrder.Id,
            PreviousStatus = previousStatus,
            NewStatus = newStatus,
            ChangedBy = userId,
            Reason = cleanReason,
            CreatedAt = now
        });
        db.OutboxMessages.Add(new OutboxMessage
        {
            Type = "VendorOrderStatusChanged",
            Payload = JsonSerializer.Serialize(new
            {
                vendorOrderId = vendorOrder.Id,
                orderId = vendorOrder.OrderId,
                vendorOrder.VendorId,
                previousStatus,
                newStatus,
                reason = cleanReason
            }, JsonOptions),
            CreatedAt = now
        });
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new VendorOrderActionResult(null);
    }

    private IQueryable<Guid> ApprovedVendorIds(Guid userId) =>
        db.VendorUsers.AsNoTracking()
            .Where(member => member.UserId == userId && member.Status == "Active")
            .Join(db.Vendors.AsNoTracking().Where(vendor => vendor.Status == "Approved"),
                member => member.VendorId,
                vendor => vendor.Id,
                (_, vendor) => vendor.Id)
            .Distinct();
}
