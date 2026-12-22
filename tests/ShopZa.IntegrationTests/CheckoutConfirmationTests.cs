using Microsoft.EntityFrameworkCore;
using ShopZa.Application.Inventory;
using ShopZa.Application.Shopping;
using ShopZa.Contracts.Shopping;
using ShopZa.Infrastructure.Identity;
using ShopZa.Infrastructure.Inventory;
using ShopZa.Infrastructure.Persistence;
using ShopZa.Infrastructure.Shopping;

namespace ShopZa.IntegrationTests;

[Collection("PostgreSql")]
public sealed class CheckoutConfirmationTests
{
    [PostgreSqlFact]
    public async Task ConfirmationCreatesMultiStoreOrderReservesStockAndReplaysIdempotently()
    {
        var connectionString = Environment.GetEnvironmentVariable("SHOPZA_TEST_CONNECTION")
            ?? throw new InvalidOperationException("SHOPZA_TEST_CONNECTION is required for this test.");
        var options = new DbContextOptionsBuilder<ShopZaDbContext>()
            .UseNpgsql(connectionString)
            .Options;
        var fixture = await SeedAsync(options);

        try
        {
            CheckoutConfirmResponse confirmation;
            Guid secondQuoteId;
            await using (var db = new ShopZaDbContext(options))
            {
                var cartService = new CartService(db);
                var checkout = CreateCheckoutService(db, cartService);
                var firstQuote = await checkout.CreateQuoteAsync(
                    fixture.CustomerId, null, new CheckoutQuoteRequest("Collection"), CancellationToken.None);
                Assert.Null(firstQuote.Failure);
                fixture.ConfirmedCheckoutSessionId = firstQuote.Quote!.Id;
                var secondQuote = await checkout.CreateQuoteAsync(
                    fixture.CustomerId, null, new CheckoutQuoteRequest("Collection"), CancellationToken.None);
                Assert.Null(secondQuote.Failure);
                secondQuoteId = secondQuote.Quote!.Id;

                var result = await checkout.ConfirmAsync(
                    fixture.CustomerId, firstQuote.Quote!.Id, "checkout-confirm-test-key",
                    CancellationToken.None);
                Assert.Null(result.Failure);
                confirmation = Assert.IsType<CheckoutConfirmResponse>(result.Confirmation);
                Assert.Equal(215m, confirmation.GrandTotal);
                Assert.Equal("Pending", confirmation.PaymentStatus);
                Assert.Equal(2, confirmation.VendorOrders.Count);
                Assert.All(confirmation.VendorOrders, vendorOrder =>
                {
                    Assert.Equal("StoreCollection", vendorOrder.DeliveryMethod);
                    Assert.Equal("PendingPayment", vendorOrder.Status);
                });

                var replay = await checkout.ConfirmAsync(
                    fixture.CustomerId, firstQuote.Quote.Id, "checkout-confirm-test-key",
                    CancellationToken.None);
                Assert.Null(replay.Failure);
                Assert.Equal(confirmation.OrderId, replay.Confirmation!.OrderId);
                Assert.Equal(confirmation.OrderNumber, replay.Confirmation.OrderNumber);

                var reusedKey = await checkout.ConfirmAsync(
                    fixture.CustomerId, secondQuoteId, "checkout-confirm-test-key",
                    CancellationToken.None);
                Assert.Equal(CheckoutConfirmationFailure.IdempotencyConflict, reusedKey.Failure);

                var changedKey = await checkout.ConfirmAsync(
                    fixture.CustomerId, firstQuote.Quote.Id, "different-idempotency-key",
                    CancellationToken.None);
                Assert.Equal(CheckoutConfirmationFailure.IdempotencyConflict, changedKey.Failure);
            }

            await using (var verify = new ShopZaDbContext(options))
            {
                var order = await verify.Orders.SingleAsync(item => item.Id == confirmation.OrderId);
                Assert.Equal("PendingPayment", order.OrderStatus);
                Assert.Equal(15m, order.VatTotal);
                Assert.Equal(0m, order.DiscountTotal);
                var history = await verify.OrderStatusHistory
                    .Where(item => item.OrderId == confirmation.OrderId ||
                        confirmation.VendorOrders.Select(vendorOrder => vendorOrder.VendorOrderId)
                            .Contains(item.VendorOrderId!.Value))
                    .ToListAsync();
                Assert.Equal(3, history.Count);

                var vendorOrders = await verify.VendorOrders
                    .Where(item => item.OrderId == confirmation.OrderId)
                    .ToListAsync();
                Assert.All(vendorOrders, vendorOrder =>
                {
                    Assert.Null(vendorOrder.CommissionAmount);
                    Assert.Null(vendorOrder.VendorPayableAmount);
                });

                var orderItems = await verify.OrderItems
                    .Where(item => vendorOrders.Select(vendorOrder => vendorOrder.Id)
                        .Contains(item.VendorOrderId))
                    .ToDictionaryAsync(item => item.ProductId);
                Assert.Equal(2, orderItems.Count);
                Assert.Equal(15m, orderItems[fixture.StandardProductId].VatAmount);
                Assert.Equal(15m, orderItems[fixture.StandardProductId].VatRate);
                Assert.Equal(0m, orderItems[fixture.ZeroRatedProductId].VatAmount);
                Assert.Equal(0m, orderItems[fixture.ZeroRatedProductId].VatRate);

                var reservations = await verify.StockReservations
                    .Where(item => item.CheckoutSessionId == fixture.ConfirmedCheckoutSessionId)
                    .ToListAsync();
                Assert.Equal(2, reservations.Count);
                Assert.All(reservations, reservation => Assert.Equal("Active", reservation.Status));
                var inventory = await verify.InventoryItems
                    .Where(item => fixture.ProductIds.Contains(item.ProductId))
                    .ToDictionaryAsync(item => item.ProductId);
                Assert.All(inventory.Values, item => Assert.Equal(1, item.ReservedQuantity));

                var cartService = new CartService(verify);
                var remainingCart = await cartService.GetAsync(
                    fixture.CustomerId, null, CancellationToken.None);
                Assert.Equal(0, remainingCart.Cart!.ItemCount);
                Assert.Equal(1, await verify.Orders.CountAsync(item => item.CheckoutSessionId ==
                    fixture.ConfirmedCheckoutSessionId));
                var orderMessages = await verify.OutboxMessages
                    .Where(item => item.Type == "OrderCreated")
                    .ToListAsync();
                Assert.Equal(1, orderMessages.Count(message =>
                    message.Payload.Contains(confirmation.OrderId.ToString())));
            }
        }
        finally
        {
            await CleanupAsync(options, fixture);
        }
    }

    private static CheckoutService CreateCheckoutService(
        ShopZaDbContext db, ICartService cartService) =>
        new(
            db,
            cartService,
            new StockReservationService(
                db, TimeProvider.System, new StockReservationPolicy(TimeSpan.FromMinutes(15))),
            new StubDeliveryQuoteProvider(),
            TimeProvider.System,
            new CheckoutVatPolicy(15m));

    private static async Task<ConfirmationFixture> SeedAsync(
        DbContextOptions<ShopZaDbContext> options)
    {
        await using var db = new ShopZaDbContext(options);
        await db.Database.MigrateAsync();
        var now = DateTimeOffset.UtcNow;
        var customerId = Guid.NewGuid();
        var vendorId = Guid.NewGuid();
        var categoryId = Guid.NewGuid();
        var firstStoreId = Guid.NewGuid();
        var secondStoreId = Guid.NewGuid();
        var standardProductId = Guid.NewGuid();
        var zeroRatedProductId = Guid.NewGuid();

        db.Users.Add(new ShopZaUser
        {
            Id = customerId,
            UserName = $"{customerId:N}@example.test",
            NormalizedUserName = $"{customerId:N}@EXAMPLE.TEST",
            Email = $"{customerId:N}@example.test",
            NormalizedEmail = $"{customerId:N}@EXAMPLE.TEST",
            FirstName = "Order",
            LastName = "Test",
            Status = "Active",
            CreatedAt = now,
            UpdatedAt = now
        });
        db.Vendors.Add(new Vendor
        {
            Id = vendorId,
            BusinessName = "Checkout Confirmation Test",
            TradingName = "Checkout Confirmation Test",
            RegistrationNumber = $"CONF-{vendorId:N}",
            BusinessType = "Company",
            ContactPerson = "Test Owner",
            Email = $"{vendorId:N}@example.test",
            PhoneNumber = "+27115550100",
            City = "Johannesburg",
            Province = "Gauteng",
            Status = "Approved",
            VerificationStatus = "Verified",
            AgreementVersion = "1",
            CreatedAt = now,
            UpdatedAt = now
        });
        db.Categories.Add(new Category
        {
            Id = categoryId,
            Name = "Checkout confirmation test",
            Slug = $"confirm-{categoryId:N}",
            IsActive = true
        });
        db.Stores.AddRange(
            NewStore(firstStoreId, vendorId, "First confirmation store"),
            NewStore(secondStoreId, vendorId, "Second confirmation store"));
        db.Products.AddRange(
            NewProduct(standardProductId, firstStoreId, categoryId, "Standard VAT product", 115m, "Standard"),
            NewProduct(zeroRatedProductId, secondStoreId, categoryId, "Zero-rated product", 100m, "ZeroRated"));
        db.InventoryItems.AddRange(
            NewInventory(standardProductId, firstStoreId),
            NewInventory(zeroRatedProductId, secondStoreId));
        await db.SaveChangesAsync();

        var cartService = new CartService(db);
        var firstLine = await cartService.AddAsync(
            customerId, null, new AddCartItemRequest(standardProductId, null, 1), CancellationToken.None);
        var secondLine = await cartService.AddAsync(
            customerId, null, new AddCartItemRequest(zeroRatedProductId, null, 1), CancellationToken.None);
        Assert.Null(firstLine.Failure);
        Assert.Null(secondLine.Failure);

        return new ConfirmationFixture(
            customerId,
            vendorId,
            categoryId,
            [firstStoreId, secondStoreId],
            [standardProductId, zeroRatedProductId],
            standardProductId,
            zeroRatedProductId);
    }

    private static Store NewStore(Guid id, Guid vendorId, string name) => new()
    {
        Id = id,
        VendorId = vendorId,
        Name = name,
        Slug = $"confirm-{id:N}",
        Address = "1 Test Road",
        City = "Johannesburg",
        Province = "Gauteng",
        PhoneNumber = "+27115550100",
        MainCategory = "General",
        CollectionEnabled = true,
        Status = "Approved",
        CreatedAt = DateTimeOffset.UtcNow,
        UpdatedAt = DateTimeOffset.UtcNow
    };

    private static Product NewProduct(
        Guid id, Guid storeId, Guid categoryId, string name, decimal price, string vatCategory) => new()
    {
        Id = id,
        StoreId = storeId,
        CategoryId = categoryId,
        Name = name,
        Slug = $"confirm-{id:N}",
        Description = "A product for order confirmation tests.",
        Sku = $"CONF-{id:N}",
        Price = price,
        VatCategory = vatCategory,
        Status = "Approved",
        CreatedAt = DateTimeOffset.UtcNow,
        UpdatedAt = DateTimeOffset.UtcNow
    };

    private static InventoryItem NewInventory(Guid productId, Guid storeId) => new()
    {
        Id = Guid.CreateVersion7(),
        ProductId = productId,
        StoreId = storeId,
        PhysicalQuantity = 2,
        ReservedQuantity = 0,
        UpdatedAt = DateTimeOffset.UtcNow
    };

    private static async Task CleanupAsync(
        DbContextOptions<ShopZaDbContext> options, ConfirmationFixture fixture)
    {
        await using var db = new ShopZaDbContext(options);
        var sessions = await db.CheckoutSessions
            .Where(session => session.CustomerId == fixture.CustomerId)
            .ToListAsync();
        var sessionIds = sessions.Select(session => session.Id).ToArray();
        var orders = await db.Orders
            .Where(order => order.CustomerId == fixture.CustomerId)
            .ToListAsync();
        var orderIds = orders.Select(order => order.Id).ToArray();
        var vendorOrderIds = await db.VendorOrders
            .Where(order => orderIds.Contains(order.OrderId))
            .Select(order => order.Id)
            .ToArrayAsync();
        var inventoryIds = await db.InventoryItems
            .Where(item => fixture.ProductIds.Contains(item.ProductId))
            .Select(item => item.Id)
            .ToArrayAsync();
        var orderIdTokens = orderIds.Select(id => id.ToString()).ToArray();
        var outboxMessages = await db.OutboxMessages
            .Where(message => message.Type == "OrderCreated")
            .ToListAsync();

        db.OrderStatusHistory.RemoveRange(db.OrderStatusHistory
            .Where(history => vendorOrderIds.Contains(history.VendorOrderId!.Value)));
        db.OrderItems.RemoveRange(db.OrderItems
            .Where(item => vendorOrderIds.Contains(item.VendorOrderId)));
        db.VendorOrders.RemoveRange(db.VendorOrders.Where(order => orderIds.Contains(order.OrderId)));
        db.Orders.RemoveRange(orders);
        db.OutboxMessages.RemoveRange(outboxMessages.Where(message =>
            orderIdTokens.Any(orderId => message.Payload.Contains(orderId))));
        db.StockMovements.RemoveRange(db.StockMovements
            .Where(movement => inventoryIds.Contains(movement.InventoryItemId)));
        db.StockReservations.RemoveRange(db.StockReservations
            .Where(reservation => sessionIds.Contains(reservation.CheckoutSessionId)));
        db.DeliveryQuotes.RemoveRange(db.DeliveryQuotes
            .Where(quote => sessionIds.Contains(quote.CheckoutSessionId)));
        db.CheckoutSessions.RemoveRange(sessions);
        db.Carts.RemoveRange(db.Carts.Where(cart => cart.CustomerId == fixture.CustomerId));
        db.InventoryItems.RemoveRange(db.InventoryItems
            .Where(item => fixture.ProductIds.Contains(item.ProductId)));
        db.Products.RemoveRange(db.Products
            .Where(product => fixture.ProductIds.Contains(product.Id)));
        db.Stores.RemoveRange(db.Stores.Where(store => fixture.StoreIds.Contains(store.Id)));
        db.Vendors.RemoveRange(db.Vendors.Where(vendor => vendor.Id == fixture.VendorId));
        db.Categories.RemoveRange(db.Categories.Where(category => category.Id == fixture.CategoryId));
        db.Users.RemoveRange(db.Users.Where(user => user.Id == fixture.CustomerId));
        await db.SaveChangesAsync();
    }

    private sealed record ConfirmationFixture(
        Guid CustomerId,
        Guid VendorId,
        Guid CategoryId,
        Guid[] StoreIds,
        Guid[] ProductIds,
        Guid StandardProductId,
        Guid ZeroRatedProductId)
    {
        public Guid ConfirmedCheckoutSessionId { get; set; }
    }
}
