namespace ShopZa.Contracts.Shopping;

public sealed record AddCartItemRequest(Guid ProductId, Guid? VariantId, int Quantity);

public sealed record UpdateCartItemRequest(int Quantity);

public sealed record MergeGuestCartRequest(string GuestCartToken);

public sealed record CartResponse(
    Guid Id,
    string? GuestCartToken,
    IReadOnlyList<CartStoreResponse> Stores,
    decimal Subtotal,
    decimal VatTotal,
    int ItemCount);

public sealed record CartStoreResponse(
    Guid StoreId,
    string StoreName,
    IReadOnlyList<CartLineResponse> Items,
    decimal Subtotal);

public sealed record CartLineResponse(
    Guid Id,
    Guid ProductId,
    Guid? VariantId,
    string Name,
    string? Sku,
    decimal UnitPrice,
    decimal VatRate,
    int Quantity,
    decimal LineTotal,
    bool Available,
    string? UnavailableReason);
