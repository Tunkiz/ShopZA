using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using ShopZa.Application.Orders;
using ShopZa.Contracts.Orders;
using ShopZa.Infrastructure.Persistence;

namespace ShopZa.Infrastructure.Orders;

public sealed class AdminOrderService(ShopZaDbContext db) : IAdminOrderService
{
    public async Task<AdminOrderPage?> ListAsync(Guid actorId, int page, int pageSize, string? status, string? payment,
        string? search, CancellationToken cancellationToken)
    {
        status = status?.Trim();
        payment = payment?.Trim();
        search = search?.Trim();
        var offset = ((long)page - 1) * pageSize;
        if (page < 1 || pageSize is < 1 or > 100 || offset > int.MaxValue ||
            status?.Length > 100 || payment?.Length > 100 || search?.Length > 100)
            return null;

        var query = db.Orders.AsNoTracking().AsQueryable();
        if (!string.IsNullOrEmpty(status)) query = query.Where(o => o.OrderStatus == status);
        if (!string.IsNullOrEmpty(payment)) query = query.Where(o => o.PaymentStatus == payment);
        if (!string.IsNullOrEmpty(search))
        {
            var term = search.ToLowerInvariant();
            var hasCustomerId = Guid.TryParse(search, out var customerId);
            query = query.Where(o => o.OrderNumber.ToLower().Contains(term) || hasCustomerId && o.CustomerId == customerId ||
                db.VendorOrders.Any(v => v.OrderId == o.Id &&
                    (v.VendorOrderNumber.ToLower().Contains(term) ||
                     db.Stores.Any(s => s.Id == v.StoreId && s.Name.ToLower().Contains(term)))));
        }
        var count = await query.CountAsync(cancellationToken);
        var orders = await query.OrderByDescending(o => o.CreatedAt).ThenBy(o => o.Id)
            .Skip((int)offset).Take(pageSize)
            .Select(o => new { o.Id, o.OrderNumber, o.CustomerId, o.CreatedAt, o.GrandTotal,
                o.Currency, o.PaymentStatus, o.OrderStatus }).ToListAsync(cancellationToken);
        var ids = orders.Select(o => o.Id).ToArray();
        var stores = await (from v in db.VendorOrders.AsNoTracking()
            join s in db.Stores.AsNoTracking() on v.StoreId equals s.Id
            where ids.Contains(v.OrderId)
            select new { v.OrderId, s.Name }).ToListAsync(cancellationToken);
        foreach (var order in orders)
            AddOrderViewedEvent(actorId, order.Id);
        await db.SaveChangesAsync(cancellationToken);
        return new AdminOrderPage(orders.Select(o => new AdminOrderSummary(o.Id, o.OrderNumber, o.CustomerId,
            o.CreatedAt, o.GrandTotal, o.Currency, o.PaymentStatus, o.OrderStatus,
            stores.Where(s => s.OrderId == o.Id).Select(s => s.Name).Distinct().Order().ToArray())).ToArray(),
            page, pageSize, count);
    }

    public async Task<AdminOrderDetail?> GetAsync(Guid actorId, Guid id, CancellationToken cancellationToken)
    {
        var order = await db.Orders.AsNoTracking().SingleOrDefaultAsync(o => o.Id == id, cancellationToken);
        if (order is null) return null;
        var vendors = await (from v in db.VendorOrders.AsNoTracking()
            join s in db.Stores.AsNoTracking() on v.StoreId equals s.Id
            where v.OrderId == id
            orderby v.CreatedAt, v.Id
            select new { v.Id, v.VendorOrderNumber, v.StoreId, StoreName = s.Name,
                v.DeliveryMethod, v.Status, v.Subtotal, v.DeliveryFee }).ToListAsync(cancellationToken);
        var vendorIds = vendors.Select(v => v.Id).ToArray();
        var items = await db.OrderItems.AsNoTracking().Where(i => vendorIds.Contains(i.VendorOrderId))
            .OrderBy(i => i.Id).ToListAsync(cancellationToken);
        var history = await db.OrderStatusHistory.AsNoTracking()
            .Where(h => h.OrderId == id || (h.VendorOrderId != null && vendorIds.Contains(h.VendorOrderId.Value)))
            .OrderByDescending(h => h.CreatedAt).ThenByDescending(h => h.Id)
            .Select(h => new AdminOrderHistory(h.VendorOrderId, h.PreviousStatus, h.NewStatus, h.CreatedAt))
            .ToListAsync(cancellationToken);
        var payments = await db.Payments.AsNoTracking().Where(p => p.OrderId == id)
            .OrderByDescending(p => p.CreatedAt).ThenBy(p => p.Id)
            .Select(p => new AdminPayment(p.Id, p.Provider, p.ProviderReference, p.Status,
                p.Amount, p.Currency, p.CreatedAt)).ToListAsync(cancellationToken);
        AddOrderViewedEvent(actorId, id);
        await db.SaveChangesAsync(cancellationToken);
        return new AdminOrderDetail(order.Id, order.OrderNumber, order.CustomerId, City(order.DeliveryAddressSnapshot),
            order.CreatedAt, order.OrderStatus, order.PaymentStatus, order.Subtotal, order.DeliveryTotal,
            order.DiscountTotal, order.VatTotal, order.GrandTotal, order.Currency,
            vendors.Select(v => new AdminVendorOrder(v.Id, v.VendorOrderNumber, v.StoreId, v.StoreName,
                v.DeliveryMethod, v.Status, v.Subtotal, v.DeliveryFee,
                items.Where(i => i.VendorOrderId == v.Id).Select(i => new AdminOrderItem(i.ProductNameSnapshot,
                    i.SkuSnapshot, i.VariantSnapshot, i.Quantity, i.UnitPrice, i.LineTotal, i.VatRate, i.VatAmount)).ToArray())).ToArray(),
            history, payments);
    }

    private static string? City(string? snapshot)
    {
        if (snapshot is null) return null;
        using var json = JsonDocument.Parse(snapshot);
        return json.RootElement.ValueKind == JsonValueKind.Object &&
            json.RootElement.TryGetProperty("city", out var city) && city.ValueKind == JsonValueKind.String
            ? city.GetString() : null;
    }

    private void AddOrderViewedEvent(Guid actorId, Guid orderId) =>
        db.AdminSecurityEvents.Add(new AdminSecurityEvent
        {
            Id = Guid.CreateVersion7(),
            ActorId = actorId,
            TargetId = orderId,
            Event = "AdministratorOrderViewed",
            CreatedAt = DateTimeOffset.UtcNow
        });
}
