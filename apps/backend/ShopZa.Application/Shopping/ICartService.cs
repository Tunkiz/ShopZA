using ShopZa.Contracts.Shopping;

namespace ShopZa.Application.Shopping;

public sealed record CartResult(CartResponse? Cart, CartFailure? Failure);

public enum CartFailure
{
    ProductNotFound,
    ProductUnavailable,
    StoreUnavailable,
    InsufficientStock,
    CartItemNotFound,
    InvalidQuantity,
    GuestCartNotFound
}

public interface ICartService
{
    Task<CartResult> GetAsync(Guid? customerId, string? guestCartToken, CancellationToken cancellationToken);
    Task<CartResult> AddAsync(Guid? customerId, string? guestCartToken, AddCartItemRequest request, CancellationToken cancellationToken);
    Task<CartResult> UpdateAsync(Guid? customerId, string? guestCartToken, Guid cartItemId, UpdateCartItemRequest request, CancellationToken cancellationToken);
    Task<CartResult> RemoveAsync(Guid? customerId, string? guestCartToken, Guid cartItemId, CancellationToken cancellationToken);
    Task<CartResult> MergeAsync(Guid customerId, string guestCartToken, CancellationToken cancellationToken);
}
