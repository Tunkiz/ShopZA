using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using ShopZa.Application.Inventory;
using ShopZa.Application.Shopping;
using ShopZa.Contracts.Inventory;
using ShopZa.Contracts.Shopping;
using ShopZa.Infrastructure.Persistence;

namespace ShopZa.Infrastructure.Shopping;

public sealed class CheckoutService(
    ShopZaDbContext db,
    ICartService carts,
    IStockReservationService reservations,
    IDeliveryQuoteProvider deliveryQuoteProvider,
    TimeProvider timeProvider,
    CheckoutVatPolicy vatPolicy) : ICheckoutService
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

    public async Task<CheckoutConfirmationResult> ConfirmAsync(
        Guid customerId,
        Guid checkoutSessionId,
        string? idempotencyKey,
        CancellationToken cancellationToken)
    {
        var key = idempotencyKey?.Trim();
        if (customerId == Guid.Empty || checkoutSessionId == Guid.Empty ||
            string.IsNullOrEmpty(key) || key.Length > 200 ||
            key.Any(char.IsControl))
            return new CheckoutConfirmationResult(null, CheckoutConfirmationFailure.InvalidRequest);

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT pg_advisory_xact_lock(hashtext({key}))", cancellationToken);

        var priorRequest = await db.CheckoutSessions.AsNoTracking()
            .SingleOrDefaultAsync(session => session.IdempotencyKey == key, cancellationToken);
        if (priorRequest is not null)
        {
            if (priorRequest.CustomerId != customerId ||
                priorRequest.Id != checkoutSessionId ||
                priorRequest.OrderId is not { } priorOrderId)
                return new CheckoutConfirmationResult(null, CheckoutConfirmationFailure.IdempotencyConflict);

            var priorConfirmation = await LoadConfirmationAsync(priorOrderId, customerId, cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return new CheckoutConfirmationResult(priorConfirmation, null);
        }

        var session = await db.CheckoutSessions.FromSqlInterpolated($"""
            SELECT * FROM shopping."CheckoutSessions"
            WHERE "Id" = {checkoutSessionId}
            FOR UPDATE
            """).SingleOrDefaultAsync(cancellationToken);
        if (session?.CustomerId != customerId)
            return new CheckoutConfirmationResult(null, CheckoutConfirmationFailure.QuoteNotFound);

        if (session.IdempotencyKey is not null)
        {
            if (session.IdempotencyKey != key || session.OrderId is not { } foundOrderId)
                return new CheckoutConfirmationResult(null, CheckoutConfirmationFailure.IdempotencyConflict);

            var confirmation = await LoadConfirmationAsync(foundOrderId, customerId, cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return new CheckoutConfirmationResult(confirmation, null);
        }

        if (session.Status != "Quoted")
            return new CheckoutConfirmationResult(null, CheckoutConfirmationFailure.CheckoutNotQuoted);

        var now = timeProvider.GetUtcNow();
        if (session.QuoteExpiresAt <= now)
            return new CheckoutConfirmationResult(null, CheckoutConfirmationFailure.QuoteExpired);

        var quote = JsonSerializer.Deserialize<CheckoutQuoteResponse>(session.QuoteTotals, JsonOptions)
            ?? throw new InvalidOperationException("The saved checkout quote is invalid.");
        var snapshotLines = JsonSerializer.Deserialize<CartLineSnapshot[]>(session.CartSnapshot, JsonOptions);
        if (quote.Id != checkoutSessionId || quote.GrandTotal is null ||
            quote.DeliveryTotal is null || quote.Stores.Count == 0 ||
            quote.Stores.Any(store => !store.Available) ||
            snapshotLines is null || snapshotLines.Length == 0)
            return new CheckoutConfirmationResult(null, CheckoutConfirmationFailure.CartUnavailable);

        var cartResult = await carts.GetAsync(customerId, null, cancellationToken);
        var cart = cartResult.Cart;
        if (cart is null || cart.Id != session.CartId || cart.ItemCount == 0)
            return new CheckoutConfirmationResult(null, CheckoutConfirmationFailure.CartChanged);

        var currentLines = cart.Stores.SelectMany(store => store.Items).ToArray();
        if (currentLines.Length != snapshotLines.Length ||
            snapshotLines.Select(line => line.CartItemId).Distinct().Count() != snapshotLines.Length)
            return new CheckoutConfirmationResult(null, CheckoutConfirmationFailure.CartChanged);
        if (currentLines.Any(line => !line.Available))
            return new CheckoutConfirmationResult(null, CheckoutConfirmationFailure.CartUnavailable);

        var currentLinesById = currentLines.ToDictionary(line => line.Id);
        var storeIdByCartItemId = cart.Stores
            .SelectMany(store => store.Items.Select(line =>
                (CartItemId: line.Id, StoreId: store.StoreId)))
            .ToDictionary(line => line.CartItemId, line => line.StoreId);
        foreach (var line in snapshotLines)
        {
            if (!currentLinesById.TryGetValue(line.CartItemId, out var currentLine) ||
                currentLine.ProductId != line.ProductId ||
                currentLine.VariantId != line.VariantId ||
                currentLine.Name != line.Name ||
                currentLine.Sku != line.Sku ||
                currentLine.UnitPrice != line.UnitPrice ||
                currentLine.Quantity != line.Quantity ||
                currentLine.LineTotal != line.LineTotal)
                return new CheckoutConfirmationResult(null, CheckoutConfirmationFailure.CartChanged);
        }

        var quoteStoresById = quote.Stores.ToDictionary(store => store.StoreId);
        if (quoteStoresById.Count != cart.Stores.Count ||
            cart.Stores.Any(store => !quoteStoresById.TryGetValue(store.StoreId, out var quotedStore) ||
                quotedStore.StoreName != store.StoreName ||
                quotedStore.ItemSubtotal != store.Subtotal ||
                quotedStore.Items.Count != store.Items.Count))
            return new CheckoutConfirmationResult(null, CheckoutConfirmationFailure.CartChanged);

        foreach (var store in cart.Stores)
        {
            var quotedStore = quoteStoresById[store.StoreId];
            var quotedLines = quotedStore.Items.ToDictionary(line => line.CartItemId);
            if (store.Items.Any(line => !quotedLines.TryGetValue(line.Id, out var quotedLine) ||
                quotedLine.ProductId != line.ProductId ||
                quotedLine.VariantId != line.VariantId ||
                quotedLine.Name != line.Name ||
                quotedLine.Sku != line.Sku ||
                quotedLine.UnitPrice != line.UnitPrice ||
                quotedLine.Quantity != line.Quantity ||
                quotedLine.LineTotal != line.LineTotal))
                return new CheckoutConfirmationResult(null, CheckoutConfirmationFailure.CartChanged);
        }

        if (cart.Subtotal != quote.ItemSubtotal)
            return new CheckoutConfirmationResult(null, CheckoutConfirmationFailure.CartChanged);

        var productIds = snapshotLines.Select(line => line.ProductId).Distinct().ToArray();
        var products = await db.Products.AsNoTracking()
            .Where(product => productIds.Contains(product.Id))
            .ToDictionaryAsync(product => product.Id, cancellationToken);
        if (products.Count != productIds.Length ||
            snapshotLines.Any(line => products[line.ProductId].VatCategory != line.VatCategory))
            return new CheckoutConfirmationResult(null, CheckoutConfirmationFailure.CartChanged);

        var variantIds = snapshotLines.Where(line => line.VariantId.HasValue)
            .Select(line => line.VariantId!.Value).Distinct().ToArray();
        var variants = await db.ProductVariants.AsNoTracking()
            .Where(variant => variantIds.Contains(variant.Id))
            .ToDictionaryAsync(variant => variant.Id, cancellationToken);
        if (snapshotLines.Any(line => line.VariantId is { } variantId &&
                (!variants.TryGetValue(variantId, out var variant) ||
                 !variant.IsActive || variant.ProductId != line.ProductId)))
            return new CheckoutConfirmationResult(null, CheckoutConfirmationFailure.CartUnavailable);

        if (quote.FulfilmentMethod == "Delivery")
        {
            var deliveryQuotes = await db.DeliveryQuotes.AsNoTracking()
                .Where(deliveryQuote => deliveryQuote.CheckoutSessionId == checkoutSessionId)
                .ToDictionaryAsync(deliveryQuote => deliveryQuote.StoreId, cancellationToken);
            if (deliveryQuotes.Count != quote.Stores.Count ||
                quote.Stores.Any(store => !deliveryQuotes.TryGetValue(store.StoreId, out var deliveryQuote) ||
                    deliveryQuote.Status != "Available" ||
                    deliveryQuote.ExpiresAt <= now ||
                    deliveryQuote.Amount != store.DeliveryFee))
                return new CheckoutConfirmationResult(null, CheckoutConfirmationFailure.DeliveryQuoteExpired);
        }
        else if (quote.FulfilmentMethod != "Collection")
            return new CheckoutConfirmationResult(null, CheckoutConfirmationFailure.CartUnavailable);

        var storeIds = quote.Stores.Select(store => store.StoreId).ToArray();
        var stores = await db.Stores.AsNoTracking()
            .Where(store => storeIds.Contains(store.Id))
            .ToDictionaryAsync(store => store.Id, cancellationToken);
        if (stores.Count != storeIds.Length)
            return new CheckoutConfirmationResult(null, CheckoutConfirmationFailure.CartUnavailable);

        var inventory = await db.InventoryItems.AsNoTracking()
            .Where(item => productIds.Contains(item.ProductId))
            .ToListAsync(cancellationToken);
        var inventoryByProductAndVariant = inventory.ToDictionary(
            item => (item.ProductId, item.VariantId));
        var reservationLines = new List<StockReservationRequestLine>(snapshotLines.Length);
        foreach (var line in snapshotLines)
        {
            if (!inventoryByProductAndVariant.TryGetValue((line.ProductId, line.VariantId), out var item))
                return new CheckoutConfirmationResult(null, CheckoutConfirmationFailure.CartUnavailable);
            reservationLines.Add(new StockReservationRequestLine(item.Id, line.Quantity));
        }

        var reservation = await reservations.ReserveAsync(
            checkoutSessionId, customerId, reservationLines, cancellationToken);
        if (reservation.Failure is not null)
        {
            var failure = reservation.Failure == StockReservationFailure.InsufficientStock
                ? CheckoutConfirmationFailure.InsufficientStock
                : CheckoutConfirmationFailure.ReservationConflict;
            return new CheckoutConfirmationResult(null, failure);
        }

        var orderSequence = await db.Database
            .SqlQueryRaw<long>("SELECT nextval('orders.\"OrderNumberSequence\"') AS \"Value\"")
            .SingleAsync(cancellationToken);
        var orderNumber = $"SZ-{orderSequence:D6}";
        var orderId = Guid.CreateVersion7();
        var vendorOrders = new List<VendorOrder>(quote.Stores.Count);
        var orderItems = new List<OrderItem>(snapshotLines.Length);
        var statusHistory = new List<OrderStatusHistory>(quote.Stores.Count + 1)
        {
            new()
            {
                Id = Guid.CreateVersion7(),
                OrderId = orderId,
                PreviousStatus = null,
                NewStatus = "PendingPayment",
                ChangedBy = customerId,
                CreatedAt = now
            }
        };
        var vatTotal = 0m;
        var suffixIndex = 0;

        foreach (var storeQuote in quote.Stores.OrderBy(store => store.StoreId))
        {
            var store = stores[storeQuote.StoreId];
            var vendorOrderId = Guid.CreateVersion7();
            var vendorOrder = new VendorOrder
            {
                Id = vendorOrderId,
                OrderId = orderId,
                VendorId = store.VendorId,
                StoreId = store.Id,
                VendorOrderNumber = $"{orderNumber}-{ToOrderSuffix(suffixIndex++)}",
                Subtotal = storeQuote.ItemSubtotal,
                DeliveryFee = storeQuote.DeliveryFee ?? 0m,
                DeliveryMethod = quote.FulfilmentMethod == "Collection" ? "StoreCollection" : "Courier",
                Status = "PendingPayment",
                CreatedAt = now,
                UpdatedAt = now
            };
            vendorOrders.Add(vendorOrder);

            var storeLines = storeQuote.Items.ToDictionary(line => line.CartItemId);
            foreach (var snapshotLine in snapshotLines.Where(line =>
                         storeIdByCartItemId[line.CartItemId] == store.Id))
            {
                var quoteLine = storeLines[snapshotLine.CartItemId];
                var product = products[snapshotLine.ProductId];
                var vatRate = product.VatCategory switch
                {
                    "Standard" => vatPolicy.StandardRatePercent,
                    "ZeroRated" or "Exempt" => 0m,
                    _ => throw new InvalidOperationException(
                        $"Unsupported VAT category '{product.VatCategory}' on product {product.Id}.")
                };
                var vatAmount = Math.Round(
                    quoteLine.LineTotal * vatRate / (100m + vatRate),
                    2, MidpointRounding.AwayFromZero);
                vatTotal += vatAmount;
                var variantSnapshot = snapshotLine.VariantId is { } variantId
                    ? CreateVariantSnapshot(variants[variantId])
                    : null;
                orderItems.Add(new OrderItem
                {
                    Id = Guid.CreateVersion7(),
                    VendorOrderId = vendorOrderId,
                    ProductId = product.Id,
                    ProductNameSnapshot = quoteLine.Name,
                    SkuSnapshot = quoteLine.Sku,
                    UnitPrice = quoteLine.UnitPrice,
                    Quantity = quoteLine.Quantity,
                    LineTotal = quoteLine.LineTotal,
                    VatRate = vatRate,
                    VatAmount = vatAmount,
                    VariantSnapshot = variantSnapshot
                });
            }

            statusHistory.Add(new OrderStatusHistory
            {
                Id = Guid.CreateVersion7(),
                VendorOrderId = vendorOrderId,
                PreviousStatus = null,
                NewStatus = vendorOrder.Status,
                ChangedBy = customerId,
                CreatedAt = now
            });
        }

        var order = new Order
        {
            Id = orderId,
            CheckoutSessionId = checkoutSessionId,
            OrderNumber = orderNumber,
            CustomerId = customerId,
            DeliveryAddressSnapshot = session.DeliveryAddressSnapshot,
            Subtotal = quote.ItemSubtotal,
            DeliveryTotal = quote.DeliveryTotal.Value,
            DiscountTotal = 0m,
            VatTotal = vatTotal,
            GrandTotal = quote.GrandTotal.Value,
            Currency = quote.Currency,
            PaymentStatus = "Pending",
            OrderStatus = "PendingPayment",
            CreatedAt = now,
            UpdatedAt = now
        };

        db.Orders.Add(order);
        db.VendorOrders.AddRange(vendorOrders);
        db.OrderItems.AddRange(orderItems);
        db.OrderStatusHistory.AddRange(statusHistory);
        db.OutboxMessages.Add(new OutboxMessage
        {
            Type = "OrderCreated",
            Payload = JsonSerializer.Serialize(new
            {
                orderId,
                orderNumber,
                customerId,
                vendorOrderIds = vendorOrders.Select(vendorOrder => vendorOrder.Id)
            }, JsonOptions),
            CreatedAt = now
        });

        foreach (var line in snapshotLines)
        {
            var deletedCartItem = await db.CartItems
                .Where(item =>
                    item.CartId == cart.Id &&
                    item.Id == line.CartItemId &&
                    item.ProductId == line.ProductId &&
                    item.VariantId == line.VariantId &&
                    item.Quantity == line.Quantity)
                .ExecuteDeleteAsync(cancellationToken);
            if (deletedCartItem != 1)
                return new CheckoutConfirmationResult(null, CheckoutConfirmationFailure.CartChanged);
        }

        session.Status = "Confirmed";
        session.IdempotencyKey = key;
        session.OrderId = orderId;
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return new CheckoutConfirmationResult(
            ToConfirmationResponse(order, vendorOrders), null);
    }

    private async Task<CheckoutConfirmResponse> LoadConfirmationAsync(
        Guid orderId, Guid customerId, CancellationToken cancellationToken)
    {
        var order = await db.Orders.AsNoTracking()
            .SingleOrDefaultAsync(order => order.Id == orderId && order.CustomerId == customerId,
                cancellationToken)
            ?? throw new InvalidOperationException("The idempotent checkout order could not be loaded.");
        var vendorOrders = await db.VendorOrders.AsNoTracking()
            .Where(vendorOrder => vendorOrder.OrderId == order.Id)
            .OrderBy(vendorOrder => vendorOrder.VendorOrderNumber)
            .ToListAsync(cancellationToken);
        return ToConfirmationResponse(order, vendorOrders);
    }

    private static CheckoutConfirmResponse ToConfirmationResponse(
        Order order, IReadOnlyCollection<VendorOrder> vendorOrders) =>
        new(
            order.Id,
            order.OrderNumber,
            order.GrandTotal,
            order.Currency,
            order.PaymentStatus,
            vendorOrders.Select(vendorOrder => new CheckoutConfirmedVendorOrderResponse(
                vendorOrder.Id,
                vendorOrder.VendorOrderNumber,
                vendorOrder.StoreId,
                vendorOrder.Subtotal,
                vendorOrder.DeliveryFee,
                vendorOrder.DeliveryMethod,
                vendorOrder.Status)).ToArray());

    private static string ToOrderSuffix(int index)
    {
        var suffix = string.Empty;
        do
        {
            suffix = (char)('A' + index % 26) + suffix;
            index = index / 26 - 1;
        } while (index >= 0);
        return suffix;
    }

    private static string CreateVariantSnapshot(ProductVariant variant)
    {
        using var attributes = JsonDocument.Parse(variant.Attributes);
        return JsonSerializer.Serialize(new
        {
            variant.Id,
            variant.Sku,
            variant.Name,
            Attributes = attributes.RootElement
        }, JsonOptions);
    }

    private sealed record CartLineSnapshot(
        Guid CartItemId, Guid ProductId, Guid? VariantId, string Name, string? Sku,
        decimal UnitPrice, int Quantity, decimal LineTotal, string VatCategory);

    private sealed record DeliveryLocationSnapshot(string City, string Province);
}
