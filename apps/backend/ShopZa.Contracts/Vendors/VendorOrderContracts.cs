namespace ShopZa.Contracts.Vendors;

public sealed record VendorOrderPageResponse(
    IReadOnlyList<VendorOrderSummaryResponse> Items,
    int Page,
    int PageSize,
    int TotalCount);

public sealed record VendorOrderSummaryResponse(
    Guid VendorOrderId,
    string VendorOrderNumber,
    string OrderNumber,
    Guid StoreId,
    string StoreName,
    string DeliveryMethod,
    string Status,
    decimal Subtotal,
    decimal DeliveryFee,
    DateTimeOffset CreatedAt,
    DateTimeOffset? AcceptanceDeadline,
    int ItemCount);

public sealed record VendorOrderDetailResponse(
    Guid VendorOrderId,
    string VendorOrderNumber,
    string OrderNumber,
    Guid StoreId,
    string StoreName,
    string DeliveryMethod,
    string Status,
    decimal Subtotal,
    decimal DeliveryFee,
    DateTimeOffset CreatedAt,
    DateTimeOffset? AcceptanceDeadline,
    IReadOnlyList<VendorOrderItemResponse> Items,
    IReadOnlyList<VendorOrderHistoryResponse> History);

public sealed record VendorOrderItemResponse(
    string ProductName,
    string? Sku,
    int Quantity,
    decimal UnitPrice,
    decimal LineTotal,
    string? VariantSnapshot);

public sealed record VendorOrderHistoryResponse(
    string? PreviousStatus,
    string NewStatus,
    string? Reason,
    DateTimeOffset CreatedAt);

public sealed record VendorOrderReasonRequest(string Reason);
