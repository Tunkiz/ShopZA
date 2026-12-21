using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using ShopZa.Application.Shopping;
using ShopZa.Contracts.Shopping;
using ShopZa.Infrastructure.Persistence;

namespace ShopZa.Infrastructure.Shopping;

public sealed class CartService(ShopZaDbContext db) : ICartService
{
    public async Task<CartResult> GetAsync(Guid? customerId, string? guestCartToken, CancellationToken cancellationToken)
    {
        var cart = await FindCartAsync(customerId, guestCartToken, cancellationToken);
        return cart is null
            ? new CartResult(new CartResponse(Guid.Empty, guestCartToken, [], 0m, 0m, 0), null)
            : await BuildResponseAsync(cart, guestCartToken, cancellationToken);
    }

    public async Task<CartResult> AddAsync(Guid? customerId, string? guestCartToken, AddCartItemRequest request, CancellationToken cancellationToken)
    {
        if (request.Quantity <= 0)
            return new CartResult(null, CartFailure.InvalidQuantity);

        var product = await db.CatalogueProducts.AsNoTracking()
            .SingleOrDefaultAsync(item => item.Id == request.ProductId, cancellationToken);
        if (product is null)
            return new CartResult(null, CartFailure.ProductNotFound);
        if (!product.IsApproved || !product.IsActive)
            return new CartResult(null, CartFailure.ProductUnavailable);

        var store = await db.Stores.AsNoTracking()
            .SingleOrDefaultAsync(item => item.Id == product.StoreId, cancellationToken);
        if (store is null || !store.IsActive)
            return new CartResult(null, CartFailure.StoreUnavailable);

        var inventory = await db.InventoryItems.AsNoTracking()
            .SingleOrDefaultAsync(item =>
                item.ProductId == product.Id &&
                item.StoreId == product.StoreId &&
                item.VariantId == request.VariantId, cancellationToken);
        if (inventory is null)
            return new CartResult(null, CartFailure.InsufficientStock);

        var cart = await FindCartAsync(customerId, guestCartToken, cancellationToken);
        if (cart is null)
        {
            var created = CreateCart(customerId, guestCartToken);
            cart = created.Cart;
            guestCartToken = created.GuestCartToken;
            db.Carts.Add(cart);
        }

        var existing = cart.Items.SingleOrDefault(item =>
            item.ProductId == product.Id && item.VariantId == request.VariantId);
        var totalQuantity = (existing?.Quantity ?? 0) + request.Quantity;
        if (inventory.PhysicalQuantity - inventory.ReservedQuantity < totalQuantity)
            return new CartResult(null, CartFailure.InsufficientStock);

        if (existing is null)
        {
            var item = new CartItem
            {
                Id = Guid.NewGuid(),
                CartId = cart.Id,
                Cart = cart,
                ProductId = product.Id,
                StoreId = product.StoreId,
                VariantId = request.VariantId,
                Quantity = request.Quantity,
                AddedAt = DateTimeOffset.UtcNow
            };
            db.CartItems.Add(item);
        }
        else
            existing.Quantity = totalQuantity;

        cart.UpdatedAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(cancellationToken);
        return await BuildResponseAsync(cart, guestCartToken, cancellationToken);
    }

    public async Task<CartResult> UpdateAsync(Guid? customerId, string? guestCartToken, Guid cartItemId, UpdateCartItemRequest request, CancellationToken cancellationToken)
    {
        if (request.Quantity <= 0)
            return new CartResult(null, CartFailure.InvalidQuantity);

        var cart = await FindCartAsync(customerId, guestCartToken, cancellationToken);
        var item = cart?.Items.SingleOrDefault(entry => entry.Id == cartItemId);
        if (cart is null || item is null)
            return new CartResult(null, CartFailure.CartItemNotFound);

        var inventory = await db.InventoryItems.AsNoTracking()
            .SingleOrDefaultAsync(entry =>
                entry.ProductId == item.ProductId &&
                entry.StoreId == item.StoreId &&
                entry.VariantId == item.VariantId, cancellationToken);
        if (inventory is null || inventory.PhysicalQuantity - inventory.ReservedQuantity < request.Quantity)
            return new CartResult(null, CartFailure.InsufficientStock);

        item.Quantity = request.Quantity;
        cart.UpdatedAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(cancellationToken);
        return await BuildResponseAsync(cart, guestCartToken, cancellationToken);
    }

    public async Task<CartResult> RemoveAsync(Guid? customerId, string? guestCartToken, Guid cartItemId, CancellationToken cancellationToken)
    {
        var cart = await FindCartAsync(customerId, guestCartToken, cancellationToken);
        var item = cart?.Items.SingleOrDefault(entry => entry.Id == cartItemId);
        if (cart is null || item is null)
            return new CartResult(null, CartFailure.CartItemNotFound);

        db.CartItems.Remove(item);
        cart.UpdatedAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(cancellationToken);
        return await BuildResponseAsync(cart, guestCartToken, cancellationToken);
    }

    public async Task<CartResult> MergeAsync(Guid customerId, string guestCartToken, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(guestCartToken))
            return new CartResult(null, CartFailure.GuestCartNotFound);

        var guestHash = HashToken(guestCartToken);
        var guestCart = await db.Carts.Include(cart => cart.Items)
            .SingleOrDefaultAsync(cart => cart.GuestTokenHash == guestHash, cancellationToken);
        if (guestCart is null)
            return new CartResult(null, CartFailure.GuestCartNotFound);

        var customerCart = await db.Carts.Include(cart => cart.Items)
            .SingleOrDefaultAsync(cart => cart.CustomerId == customerId, cancellationToken);
        if (customerCart is null)
        {
            customerCart = new Cart
            {
                Id = Guid.NewGuid(),
                CustomerId = customerId,
                CreatedAt = DateTimeOffset.UtcNow,
                UpdatedAt = DateTimeOffset.UtcNow
            };
            db.Carts.Add(customerCart);
        }

        foreach (var guestItem in guestCart.Items.ToList())
        {
            var existing = customerCart.Items.SingleOrDefault(item =>
                item.ProductId == guestItem.ProductId && item.VariantId == guestItem.VariantId);
            if (existing is null)
            {
                var item = new CartItem
                {
                    Id = Guid.NewGuid(),
                    CartId = customerCart.Id,
                    Cart = customerCart,
                    ProductId = guestItem.ProductId,
                    StoreId = guestItem.StoreId,
                    VariantId = guestItem.VariantId,
                    Quantity = guestItem.Quantity,
                    AddedAt = guestItem.AddedAt
                };
                db.CartItems.Add(item);
            }
            else
            {
                existing.Quantity += guestItem.Quantity;
            }
        }

        foreach (var item in customerCart.Items)
        {
            var inventory = await db.InventoryItems.AsNoTracking()
                .SingleOrDefaultAsync(entry =>
                    entry.ProductId == item.ProductId &&
                    entry.StoreId == item.StoreId &&
                    entry.VariantId == item.VariantId, cancellationToken);
            if (inventory is null || inventory.PhysicalQuantity - inventory.ReservedQuantity < item.Quantity)
                return new CartResult(null, CartFailure.InsufficientStock);
        }

        db.CartItems.RemoveRange(guestCart.Items);
        db.Carts.Remove(guestCart);
        customerCart.UpdatedAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(cancellationToken);
        return await BuildResponseAsync(customerCart, null, cancellationToken);
    }

    private async Task<Cart?> FindCartAsync(Guid? customerId, string? guestCartToken, CancellationToken cancellationToken)
    {
        if (customerId.HasValue)
            return await db.Carts.Include(cart => cart.Items)
                .SingleOrDefaultAsync(cart => cart.CustomerId == customerId.Value, cancellationToken);

        if (string.IsNullOrWhiteSpace(guestCartToken))
            return null;

        var guestHash = HashToken(guestCartToken);
        return await db.Carts.Include(cart => cart.Items)
            .SingleOrDefaultAsync(cart => cart.GuestTokenHash == guestHash, cancellationToken);
    }

    private (Cart Cart, string? GuestCartToken) CreateCart(Guid? customerId, string? guestCartToken)
    {
        var now = DateTimeOffset.UtcNow;
        string? token = null;
        string? hash = null;
        if (!customerId.HasValue)
        {
            token = string.IsNullOrWhiteSpace(guestCartToken)
                ? Convert.ToHexString(RandomNumberGenerator.GetBytes(32)).ToLowerInvariant()
                : guestCartToken;
            hash = HashToken(token);
        }

        var cart = new Cart
        {
            Id = Guid.NewGuid(),
            CustomerId = customerId,
            GuestTokenHash = hash,
            CreatedAt = now,
            UpdatedAt = now
        };
        return (cart, token);
    }

    private async Task<CartResult> BuildResponseAsync(Cart cart, string? guestCartToken, CancellationToken cancellationToken)
    {
        var productIds = cart.Items.Select(item => item.ProductId).Distinct().ToArray();
        var storeIds = cart.Items.Select(item => item.StoreId).Distinct().ToArray();
        var products = await db.CatalogueProducts.AsNoTracking()
            .Where(product => productIds.Contains(product.Id))
            .ToDictionaryAsync(product => product.Id, cancellationToken);
        var stores = await db.Stores.AsNoTracking()
            .Where(store => storeIds.Contains(store.Id))
            .ToDictionaryAsync(store => store.Id, cancellationToken);

        var storeResponses = new List<CartStoreResponse>();
        decimal subtotal = 0m;
        decimal vatTotal = 0m;
        var itemCount = 0;

        foreach (var storeId in storeIds.OrderBy(id => id))
        {
            if (!stores.TryGetValue(storeId, out var store))
                continue;
            var storeSubtotal = 0m;
            var lines = new List<CartLineResponse>();
            foreach (var item in cart.Items.Where(entry => entry.StoreId == storeId).OrderBy(entry => entry.AddedAt))
            {
                if (!products.TryGetValue(item.ProductId, out var product))
                {
                    lines.Add(new CartLineResponse(item.Id, item.ProductId, item.VariantId, "Unavailable product", null, 0m, 0m, item.Quantity, 0m, false, "This product is no longer available."));
                    continue;
                }

                var inventory = await db.InventoryItems.AsNoTracking()
                    .SingleOrDefaultAsync(entry =>
                        entry.ProductId == item.ProductId &&
                        entry.StoreId == item.StoreId &&
                        entry.VariantId == item.VariantId, cancellationToken);
                var availableQuantity = inventory is null
                    ? 0
                    : inventory.PhysicalQuantity - inventory.ReservedQuantity;
                var available = product.IsApproved && product.IsActive && store.IsActive && availableQuantity >= item.Quantity;
                var reason = !product.IsApproved || !product.IsActive
                    ? "This product is not available."
                    : !store.IsActive
                        ? "This store is not taking orders."
                        : inventory is null
                            ? "Stock is unavailable."
                            : availableQuantity < item.Quantity
                                ? $"Only {availableQuantity} left."
                                : null;
                var lineTotal = product.UnitPrice * item.Quantity;
                var lineVat = product.VatRate == 0m
                    ? 0m
                    : lineTotal - (lineTotal / (1m + product.VatRate));
                lines.Add(new CartLineResponse(
                    item.Id, item.ProductId, item.VariantId, product.Name, product.Sku,
                    product.UnitPrice, product.VatRate, item.Quantity, lineTotal,
                    available, reason));
                if (available)
                {
                    storeSubtotal += lineTotal;
                    subtotal += lineTotal;
                    vatTotal += lineVat;
                    itemCount += item.Quantity;
                }
            }
            storeResponses.Add(new CartStoreResponse(storeId, store.Name, lines, storeSubtotal));
        }

        if (cart.GuestTokenHash is not null)
            guestCartToken ??= await FindGuestTokenAsync(cart, cancellationToken);

        return new CartResult(
            new CartResponse(cart.Id, guestCartToken, storeResponses, subtotal, vatTotal, itemCount),
            null);
    }

    private Task<string?> FindGuestTokenAsync(Cart cart, CancellationToken cancellationToken)
        => Task.FromResult<string?>(null);

    private static string HashToken(string token)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(token));
        return Convert.ToHexString(bytes).ToLowerInvariant();
    }
}
