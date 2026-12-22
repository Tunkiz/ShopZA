using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using ShopZa.Application.Deliveries;
using ShopZa.Infrastructure.Persistence;

namespace ShopZa.Infrastructure.Deliveries;

public sealed class DeliveryStatusService(
    ShopZaDbContext db,
    TimeProvider timeProvider) : IDeliveryStatusService
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task<DeliveryStatusResult> ApplyVerifiedUpdateAsync(
        Guid vendorOrderId, VerifiedDeliveryUpdate update, CancellationToken cancellationToken)
    {
        if (vendorOrderId == Guid.Empty ||
            !TryGetTransition(update, out var newStatus, out var expectedStatus))
            return new DeliveryStatusResult(DeliveryStatusFailure.InvalidRequest);

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var vendorOrder = await db.VendorOrders.FromSqlInterpolated($"""
            SELECT vendorOrder.* FROM orders."VendorOrders" AS vendorOrder
            WHERE vendorOrder."Id" = {vendorOrderId}
            FOR UPDATE OF vendorOrder
            """).AsNoTracking().SingleOrDefaultAsync(cancellationToken);
        if (vendorOrder is null)
            return new DeliveryStatusResult(DeliveryStatusFailure.NotFound);
        if (vendorOrder.DeliveryMethod != "Courier")
            return new DeliveryStatusResult(DeliveryStatusFailure.InvalidState);
        if (vendorOrder.Status == newStatus)
        {
            await transaction.CommitAsync(cancellationToken);
            return new DeliveryStatusResult(null);
        }
        if (vendorOrder.Status != expectedStatus)
            return new DeliveryStatusResult(DeliveryStatusFailure.InvalidState);

        var now = timeProvider.GetUtcNow();
        var previousStatus = vendorOrder.Status;
        var updatedRows = await db.VendorOrders
            .Where(order => order.Id == vendorOrderId && order.DeliveryMethod == "Courier" &&
                order.Status == expectedStatus)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(order => order.Status, newStatus)
                .SetProperty(order => order.UpdatedAt, now), cancellationToken);
        if (updatedRows != 1)
            return new DeliveryStatusResult(DeliveryStatusFailure.InvalidState);

        db.OrderStatusHistory.Add(new OrderStatusHistory
        {
            Id = Guid.CreateVersion7(),
            VendorOrderId = vendorOrder.Id,
            PreviousStatus = previousStatus,
            NewStatus = newStatus,
            ChangedBy = null,
            CreatedAt = now
        });
        db.OutboxMessages.Add(new OutboxMessage
        {
            Type = "VendorOrderStatusChanged",
            Payload = JsonSerializer.Serialize(new
            {
                vendorOrderId = vendorOrder.Id,
                orderId = vendorOrder.OrderId,
                previousStatus,
                newStatus,
                source = "Delivery"
            }, JsonOptions),
            CreatedAt = now
        });
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new DeliveryStatusResult(null);
    }

    private static bool TryGetTransition(
        VerifiedDeliveryUpdate update, out string newStatus, out string expectedStatus)
    {
        (newStatus, expectedStatus) = update switch
        {
            VerifiedDeliveryUpdate.CourierCollected => ("Collected", "ReadyForCollection"),
            VerifiedDeliveryUpdate.OutForDelivery => ("OutForDelivery", "Collected"),
            VerifiedDeliveryUpdate.Delivered => ("Delivered", "OutForDelivery"),
            VerifiedDeliveryUpdate.DeliveryFailed => ("DeliveryFailed", "OutForDelivery"),
            _ => (string.Empty, string.Empty)
        };
        return newStatus.Length > 0;
    }
}
