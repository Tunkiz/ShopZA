using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using ShopZa.Application.Shopping;
using ShopZa.Contracts.Shopping;
using ShopZa.Infrastructure.Persistence;

namespace ShopZa.Infrastructure.Shopping;

public sealed class CheckoutService(
    ShopZaDbContext db,
    ICartService carts,
    IDeliveryQuoteProvider deliveryQuoteProvider,
    TimeProvider timeProvider) : ICheckoutService
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private static readonly TimeSpan QuoteLifetime = TimeSpan.FromMinutes(15);

    public async Task<CheckoutQuoteResult> CreateQuoteAsync(
        Guid? customerId, string? guestCartToken, CheckoutQuoteRequest request,
        CancellationToken cancellationToken)
    {
        if (request.FulfilmentMethod is not ("Delivery" or "Collection") ||
            request.FulfilmentMethod == "Delivery" &&
            (string.IsNullOrWhiteSpace(request.DeliveryCity) ||
             string.IsNullOrWhiteSpace(request.DeliveryProvince)))
            return new CheckoutQuoteResult(null, CheckoutQuoteFailure.InvalidRequest);

        var cartResult = await carts.GetAsync(customerId, guestCartToken, cancellationToken);
        var cart = cartResult.Cart;
        if (cart is null || cart.Id == Guid.Empty || cart.ItemCount == 0)
            return new CheckoutQuoteResult(null, CheckoutQuoteFailure.CartEmpty);

        var cartLines = cart.Stores.SelectMany(store => store.Items).ToArray();
        if (cartLines.Length == 0 || cartLines.Any(item => !item.Available))
            return new CheckoutQuoteResult(null, CheckoutQuoteFailure.CartUnavailable);

        var storeIds = cart.Stores.Select(store => store.StoreId).ToArray();
        var productIds = cartLines.Select(item => item.ProductId).Distinct().ToArray();
        var stores = await db.Stores.AsNoTracking()
            .Where(store => storeIds.Contains(store.Id))
            .ToDictionaryAsync(store => store.Id, cancellationToken);
        var products = await db.Products.AsNoTracking()
            .Where(product => productIds.Contains(product.Id))
            .ToDictionaryAsync(product => product.Id, cancellationToken);
        if (stores.Count != storeIds.Length || products.Count != productIds.Length)
            return new CheckoutQuoteResult(null, CheckoutQuoteFailure.CartUnavailable);

        var now = timeProvider.GetUtcNow();
        var expiresAt = now.Add(QuoteLifetime);
        var quoteId = Guid.CreateVersion7();
        var storeQuotes = new List<CheckoutStoreQuoteResponse>();
        var quoteRows = new List<DeliveryQuote>();

        foreach (var cartStore in cart.Stores)
        {
            var store = stores[cartStore.StoreId];
            string? unavailableReason = null;
            decimal? deliveryFee = null;

            if (request.FulfilmentMethod == "Collection")
            {
                if (!store.CollectionEnabled)
                    unavailableReason = "Store collection is unavailable.";
                else
                    deliveryFee = 0m;
            }
            else
            {
                var storeProducts = cartStore.Items.Select(item => products[item.ProductId]).ToArray();
                if (storeProducts.Any(product => product.CollectionOnly))
                    unavailableReason = "One or more products are collection only.";
                else if (storeProducts.Any(product =>
                             product.WeightKg is null || product.PackedLengthCm is null ||
                             product.PackedWidthCm is null || product.PackedHeightCm is null))
                    unavailableReason = "One or more products need parcel details before delivery.";
                if (unavailableReason is null)
                {
                    var quote = await deliveryQuoteProvider.GetQuoteAsync(
                        cartStore.StoreId, request.DeliveryCity!.Trim(),
                        request.DeliveryProvince!.Trim(), cancellationToken);
                    if (quote.Amount < 0 ||
                        quote.Amount.HasValue && !string.IsNullOrWhiteSpace(quote.UnavailableReason) ||
                        !quote.Amount.HasValue && string.IsNullOrWhiteSpace(quote.UnavailableReason))
                        throw new InvalidOperationException("The delivery quote provider returned an invalid result.");
                    quoteRows.Add(new DeliveryQuote
                    {
                        Id = Guid.CreateVersion7(),
                        CheckoutSessionId = quoteId,
                        StoreId = cartStore.StoreId,
                        ProviderCode = quote.ProviderCode,
                        Amount = quote.Amount,
                        Currency = "ZAR",
                        Status = quote.Amount.HasValue ? "Available" : "Unavailable",
                        UnavailableReason = quote.UnavailableReason,
                        ProviderQuoteReference = quote.ProviderQuoteReference,
                        ExpiresAt = expiresAt
                    });
                    var providerLines = cartStore.Items.Select(item => new CheckoutQuoteLineResponse(
                        item.Id, item.ProductId, item.VariantId, item.Name, item.Sku,
                        item.UnitPrice, item.Quantity, item.LineTotal)).ToArray();
                    storeQuotes.Add(new CheckoutStoreQuoteResponse(
                        cartStore.StoreId, cartStore.StoreName, cartStore.Subtotal,
                        quote.Amount, quote.Amount.HasValue, quote.UnavailableReason, providerLines));
                    continue;
                }

                quoteRows.Add(new DeliveryQuote
                {
                    Id = Guid.CreateVersion7(),
                    CheckoutSessionId = quoteId,
                    StoreId = cartStore.StoreId,
                    ProviderCode = "stub",
                    Currency = "ZAR",
                    Status = "Unavailable",
                    UnavailableReason = unavailableReason,
                    ExpiresAt = expiresAt
                });
            }

            var lines = cartStore.Items.Select(item => new CheckoutQuoteLineResponse(
                item.Id, item.ProductId, item.VariantId, item.Name, item.Sku,
                item.UnitPrice, item.Quantity, item.LineTotal)).ToArray();
            storeQuotes.Add(new CheckoutStoreQuoteResponse(
                cartStore.StoreId, cartStore.StoreName, cartStore.Subtotal,
                deliveryFee, unavailableReason is null, unavailableReason, lines));
        }

        var allStoresAvailable = storeQuotes.All(store => store.Available);
        decimal? deliveryTotal = allStoresAvailable
            ? storeQuotes.Sum(store => store.DeliveryFee ?? 0m)
            : null;
        var response = new CheckoutQuoteResponse(
            quoteId,
            request.FulfilmentMethod,
            expiresAt,
            cart.Subtotal,
            deliveryTotal,
            allStoresAvailable && deliveryTotal.HasValue ? cart.Subtotal + deliveryTotal.Value : null,
            "ZAR",
            storeQuotes);

        var snapshotLines = cartLines.Select(item => new CartLineSnapshot(
            item.Id, item.ProductId, item.VariantId, item.Name, item.Sku,
            item.UnitPrice, item.Quantity, item.LineTotal, products[item.ProductId].VatCategory)).ToArray();
        var session = new CheckoutSession
        {
            Id = quoteId,
            CustomerId = customerId,
            GuestTokenHash = customerId.HasValue || string.IsNullOrWhiteSpace(guestCartToken)
                ? null
                : CartToken.Hash(guestCartToken),
            CartId = cart.Id,
            CartSnapshot = JsonSerializer.Serialize(snapshotLines, JsonOptions),
            DeliveryAddressSnapshot = request.FulfilmentMethod == "Delivery"
                ? JsonSerializer.Serialize(new DeliveryLocationSnapshot(
                    request.DeliveryCity!.Trim(), request.DeliveryProvince!.Trim()), JsonOptions)
                : null,
            QuoteTotals = JsonSerializer.Serialize(response, JsonOptions),
            Status = "Quoted",
            QuoteExpiresAt = expiresAt,
            CreatedAt = now
        };
        db.CheckoutSessions.Add(session);
        db.DeliveryQuotes.AddRange(quoteRows);
        await db.SaveChangesAsync(cancellationToken);

        return new CheckoutQuoteResult(response, null);
    }

    public async Task<CheckoutQuoteResult> GetQuoteAsync(
        Guid? customerId, string? guestCartToken, Guid quoteId, CancellationToken cancellationToken)
    {
        var query = db.CheckoutSessions.Where(session => session.Id == quoteId);
        if (customerId is { } id)
            query = query.Where(session => session.CustomerId == id);
        else if (!string.IsNullOrWhiteSpace(guestCartToken))
        {
            var guestTokenHash = CartToken.Hash(guestCartToken);
            query = query.Where(session => session.CustomerId == null &&
                session.GuestTokenHash == guestTokenHash);
        }
        else
            return new CheckoutQuoteResult(null, CheckoutQuoteFailure.QuoteNotFound);

        var session = await query.SingleOrDefaultAsync(cancellationToken);
        if (session is null)
            return new CheckoutQuoteResult(null, CheckoutQuoteFailure.QuoteNotFound);

        if (session.Status == "Expired" || session.QuoteExpiresAt <= timeProvider.GetUtcNow())
        {
            if (session.Status != "Expired")
            {
                session.Status = "Expired";
                await db.SaveChangesAsync(cancellationToken);
            }
            return new CheckoutQuoteResult(null, CheckoutQuoteFailure.QuoteExpired);
        }

        if (session.Status != "Quoted")
            return new CheckoutQuoteResult(null, CheckoutQuoteFailure.QuoteNotFound);

        var quote = JsonSerializer.Deserialize<CheckoutQuoteResponse>(session.QuoteTotals, JsonOptions)
            ?? throw new InvalidOperationException("The saved checkout quote is invalid.");
        return new CheckoutQuoteResult(quote, null);
    }

    private sealed record CartLineSnapshot(
        Guid CartItemId, Guid ProductId, Guid? VariantId, string Name, string? Sku,
        decimal UnitPrice, int Quantity, decimal LineTotal, string VatCategory);

    private sealed record DeliveryLocationSnapshot(string City, string Province);
}
