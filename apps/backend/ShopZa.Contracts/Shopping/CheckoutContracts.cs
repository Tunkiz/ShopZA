using System.ComponentModel.DataAnnotations;

namespace ShopZa.Contracts.Shopping;

public sealed record CheckoutQuoteRequest(
    [Required, RegularExpression("^(Delivery|Collection)$")] string FulfilmentMethod,
    [StringLength(100)] string? DeliveryCity = null,
    [StringLength(40)] string? DeliveryProvince = null);

public sealed record CheckoutQuoteResponse(
    Guid Id,
    string FulfilmentMethod,
    DateTimeOffset ExpiresAt,
    decimal ItemSubtotal,
    decimal? DeliveryTotal,
    decimal? GrandTotal,
    string Currency,
    IReadOnlyList<CheckoutStoreQuoteResponse> Stores);

public sealed record CheckoutStoreQuoteResponse(
    Guid StoreId,
    string StoreName,
    decimal ItemSubtotal,
    decimal? DeliveryFee,
    bool Available,
    string? UnavailableReason,
    IReadOnlyList<CheckoutQuoteLineResponse> Items);

public sealed record CheckoutQuoteLineResponse(
    Guid CartItemId,
    Guid ProductId,
    Guid? VariantId,
    string Name,
    string? Sku,
    decimal UnitPrice,
    int Quantity,
    decimal LineTotal);

public sealed record CheckoutConfirmRequest(Guid CheckoutSessionId);

public sealed record CheckoutConfirmResponse(
    Guid OrderId,
    string OrderNumber,
    decimal GrandTotal,
    string Currency,
    string PaymentStatus,
    IReadOnlyList<CheckoutConfirmedVendorOrderResponse> VendorOrders);

public sealed record CheckoutConfirmedVendorOrderResponse(
    Guid VendorOrderId,
    string VendorOrderNumber,
    Guid StoreId,
    decimal Subtotal,
    decimal DeliveryFee,
    string DeliveryMethod,
    string Status);
