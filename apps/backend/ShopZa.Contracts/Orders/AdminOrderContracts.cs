namespace ShopZa.Contracts.Orders;

public sealed record AdminOrderPage(IReadOnlyList<AdminOrderSummary> Items, int Page, int PageSize, int TotalCount);
public sealed record AdminOrderSummary(Guid Id, string OrderNumber, Guid CustomerId, DateTimeOffset CreatedAt,
    decimal GrandTotal, string Currency, string PaymentStatus, string OrderStatus, IReadOnlyList<string> Stores);
public sealed record AdminOrderDetail(Guid Id, string OrderNumber, Guid CustomerId, string? DeliveryCity,
    DateTimeOffset CreatedAt, string OrderStatus, string PaymentStatus, decimal Subtotal, decimal DeliveryTotal,
    decimal DiscountTotal, decimal VatTotal, decimal GrandTotal, string Currency,
    IReadOnlyList<AdminVendorOrder> VendorOrders, IReadOnlyList<AdminOrderHistory> History,
    IReadOnlyList<AdminPayment> Payments);
public sealed record AdminVendorOrder(Guid Id, string VendorOrderNumber, Guid StoreId, string StoreName,
    string DeliveryMethod, string Status, decimal Subtotal, decimal DeliveryFee, IReadOnlyList<AdminOrderItem> Items);
public sealed record AdminOrderItem(string ProductName, string? Sku, string? VariantSnapshot, int Quantity,
    decimal UnitPrice, decimal LineTotal, decimal VatRate, decimal VatAmount);
public sealed record AdminOrderHistory(Guid? VendorOrderId, string? PreviousStatus, string NewStatus, DateTimeOffset CreatedAt);
public sealed record AdminPayment(Guid Id, string Provider, string? ProviderReference, string Status,
    decimal Amount, string Currency, DateTimeOffset CreatedAt);
