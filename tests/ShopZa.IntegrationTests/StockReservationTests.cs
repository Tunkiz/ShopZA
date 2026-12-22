using Microsoft.EntityFrameworkCore;
using ShopZa.Application.Inventory;
using ShopZa.Contracts.Inventory;
using ShopZa.Infrastructure.Identity;
using ShopZa.Infrastructure.Inventory;
using ShopZa.Infrastructure.Persistence;

namespace ShopZa.IntegrationTests;

[Collection("PostgreSql")]
public sealed class StockReservationTests
{
    [PostgreSqlFact]
    public async Task ConcurrentReservationsDoNotOversellAndRetriesAreIdempotent()
    {
        var options = CreateOptions();
        var fixture = await SeedAsync(options);
        try
        {
            var start = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            var firstAttempt = ReserveAfterStartAsync(
                start.Task, options, fixture.FirstCheckoutSessionId, fixture.CustomerId,
                [new StockReservationRequestLine(fixture.AvailableInventoryItemId, 1)]);
            var secondAttempt = ReserveAfterStartAsync(
                start.Task, options, fixture.SecondCheckoutSessionId, fixture.CustomerId,
                [new StockReservationRequestLine(fixture.AvailableInventoryItemId, 1)]);
            start.SetResult(true);
            var results = await Task.WhenAll(firstAttempt, secondAttempt);

            Assert.Single(results, result => result.Failure is null);
            Assert.Single(results, result => result.Failure == StockReservationFailure.InsufficientStock);
            var winnerSessionId = results[0].Failure is null
                ? fixture.FirstCheckoutSessionId
                : fixture.SecondCheckoutSessionId;
            var retry = await ReserveAsync(options, winnerSessionId, fixture.CustomerId,
                [new StockReservationRequestLine(fixture.AvailableInventoryItemId, 1)]);
            Assert.Null(retry.Failure);
            Assert.True(retry.AlreadyApplied);

            await using var db = new ShopZaDbContext(options);
            var inventory = await db.InventoryItems.SingleAsync(
                item => item.Id == fixture.AvailableInventoryItemId);
            Assert.Equal(1, inventory.ReservedQuantity);
            Assert.Single(await db.StockReservations
                .Where(reservation => reservation.InventoryItemId == fixture.AvailableInventoryItemId)
                .ToListAsync());
        }
        finally
        {
            await CleanupAsync(options, fixture);
        }
    }

    [PostgreSqlFact]
    public async Task MultiItemReservationRollsBackWhenAnyItemIsUnavailable()
    {
        var options = CreateOptions();
        var fixture = await SeedAsync(options);
        try
        {
            var result = await ReserveAsync(options, fixture.ThirdCheckoutSessionId, fixture.CustomerId,
            [
                new StockReservationRequestLine(fixture.UnavailableInventoryItemId, 1),
                new StockReservationRequestLine(fixture.AvailableInventoryItemId, 1)
            ]);

            Assert.Equal(StockReservationFailure.InsufficientStock, result.Failure);
            await using var db = new ShopZaDbContext(options);
            var inventory = await db.InventoryItems
                .Where(item => item.Id == fixture.AvailableInventoryItemId ||
                    item.Id == fixture.UnavailableInventoryItemId)
                .ToDictionaryAsync(item => item.Id);
            Assert.Equal(0, inventory[fixture.AvailableInventoryItemId].ReservedQuantity);
            Assert.Equal(0, inventory[fixture.UnavailableInventoryItemId].ReservedQuantity);
            Assert.Empty(await db.StockReservations
                .Where(reservation => reservation.CheckoutSessionId == fixture.ThirdCheckoutSessionId)
                .ToListAsync());
            Assert.Empty(await db.StockMovements
                .Where(movement => movement.InventoryItemId == fixture.AvailableInventoryItemId)
                .ToListAsync());
        }
        finally
        {
            await CleanupAsync(options, fixture);
        }
    }

    [PostgreSqlFact]
    public async Task ReservationsCanBeReleasedExpiredAndConverted()
    {
        var options = CreateOptions();
        var fixture = await SeedAsync(options);
        try
        {
            var first = await ReserveAsync(options, fixture.FirstCheckoutSessionId, fixture.CustomerId,
                [new StockReservationRequestLine(fixture.AvailableInventoryItemId, 1)]);
            Assert.Null(first.Failure);

            await using (var db = new ShopZaDbContext(options))
            {
                var reservation = await db.StockReservations.SingleAsync(
                    item => item.CheckoutSessionId == fixture.FirstCheckoutSessionId);
                reservation.ExpiresAt = DateTimeOffset.UtcNow.AddSeconds(-1);
                await db.SaveChangesAsync();
            }

            await using (var db = new ShopZaDbContext(options))
            {
                var service = CreateService(db);
                Assert.Equal(1, await service.ReleaseExpiredAsync(CancellationToken.None));
            }

            var second = await ReserveAsync(options, fixture.SecondCheckoutSessionId, fixture.CustomerId,
                [new StockReservationRequestLine(fixture.AvailableInventoryItemId, 1)]);
            Assert.Null(second.Failure);
            var release = await ReleaseAsync(options, fixture.SecondCheckoutSessionId);
            Assert.Null(release.Failure);
            Assert.Equal(1, release.ReservationCount);
            Assert.Equal(0, (await ReleaseAsync(options, fixture.SecondCheckoutSessionId)).ReservationCount);

            var third = await ReserveAsync(options, fixture.ThirdCheckoutSessionId, fixture.CustomerId,
                [new StockReservationRequestLine(fixture.AvailableInventoryItemId, 1)]);
            Assert.Null(third.Failure);
            var orderId = Guid.NewGuid();
            var converted = await ConvertAsync(options, fixture.ThirdCheckoutSessionId, orderId);
            Assert.Null(converted.Failure);
            Assert.Equal(1, converted.ReservationCount);
            Assert.True((await ConvertAsync(options, fixture.ThirdCheckoutSessionId, orderId)).AlreadyApplied);

            await using var verify = new ShopZaDbContext(options);
            var inventory = await verify.InventoryItems.SingleAsync(
                item => item.Id == fixture.AvailableInventoryItemId);
            Assert.Equal(0, inventory.PhysicalQuantity);
            Assert.Equal(0, inventory.ReservedQuantity);
            var reservations = await verify.StockReservations
                .Where(reservation => reservation.InventoryItemId == fixture.AvailableInventoryItemId)
                .ToDictionaryAsync(reservation => reservation.CheckoutSessionId);
            Assert.Equal("Expired", reservations[fixture.FirstCheckoutSessionId].Status);
            Assert.Equal("Released", reservations[fixture.SecondCheckoutSessionId].Status);
            Assert.Equal("Converted", reservations[fixture.ThirdCheckoutSessionId].Status);
            Assert.Equal(orderId, reservations[fixture.ThirdCheckoutSessionId].OrderId);
        }
        finally
        {
            await CleanupAsync(options, fixture);
        }
    }

    private static DbContextOptions<ShopZaDbContext> CreateOptions()
    {
        var connectionString = Environment.GetEnvironmentVariable("SHOPZA_TEST_CONNECTION")
            ?? throw new InvalidOperationException("SHOPZA_TEST_CONNECTION is required for this test.");
        return new DbContextOptionsBuilder<ShopZaDbContext>()
            .UseNpgsql(connectionString)
            .Options;
    }

    private static async Task<ReservationFixture> SeedAsync(DbContextOptions<ShopZaDbContext> options)
    {
        await using var db = new ShopZaDbContext(options);
        await db.Database.MigrateAsync();
        var now = DateTimeOffset.UtcNow;
        var customerId = Guid.NewGuid();
        var vendorId = Guid.NewGuid();
        var storeId = Guid.NewGuid();
        var categoryId = Guid.NewGuid();
        var availableProductId = Guid.NewGuid();
        var unavailableProductId = Guid.NewGuid();
        var availableInventoryItemId = Guid.Parse("00000000-0000-0000-0000-000000000001");
        var unavailableInventoryItemId = Guid.Parse("00000000-0000-0000-0000-000000000002");
        var firstCheckoutSessionId = Guid.NewGuid();
        var secondCheckoutSessionId = Guid.NewGuid();
        var thirdCheckoutSessionId = Guid.NewGuid();

        db.Users.Add(new ShopZaUser
        {
            Id = customerId,
            UserName = $"{customerId:N}@example.test",
            NormalizedUserName = $"{customerId:N}@EXAMPLE.TEST",
            Email = $"{customerId:N}@example.test",
            NormalizedEmail = $"{customerId:N}@EXAMPLE.TEST",
            FirstName = "Reservation",
            LastName = "Test",
            Status = "Active",
            CreatedAt = now,
            UpdatedAt = now
        });
        db.Vendors.Add(new Vendor
        {
            Id = vendorId,
            BusinessName = "Reservation Test",
            TradingName = "Reservation Test",
            RegistrationNumber = $"RSV-{vendorId:N}",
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
            Name = "Reservation test",
            Slug = $"reservation-{categoryId:N}",
            IsActive = true
        });
        db.Stores.Add(new Store
        {
            Id = storeId,
            VendorId = vendorId,
            Name = "Reservation Store",
            Slug = $"reservation-{storeId:N}",
            Address = "1 Test Road",
            City = "Johannesburg",
            Province = "Gauteng",
            PhoneNumber = "+27115550100",
            MainCategory = "General",
            CollectionEnabled = true,
            Status = "Approved",
            CreatedAt = now,
            UpdatedAt = now
        });
        db.Products.AddRange(
            NewProduct(availableProductId, storeId, categoryId, "Available"),
            NewProduct(unavailableProductId, storeId, categoryId, "Unavailable"));
        db.InventoryItems.AddRange(
            NewInventory(availableInventoryItemId, availableProductId, storeId, 1),
            NewInventory(unavailableInventoryItemId, unavailableProductId, storeId, 0));
        db.CheckoutSessions.AddRange(
            NewSession(firstCheckoutSessionId, customerId, now),
            NewSession(secondCheckoutSessionId, customerId, now),
            NewSession(thirdCheckoutSessionId, customerId, now));
        await db.SaveChangesAsync();
        return new ReservationFixture(customerId, vendorId, storeId, categoryId,
            [availableProductId, unavailableProductId],
            [availableInventoryItemId, unavailableInventoryItemId],
            [firstCheckoutSessionId, secondCheckoutSessionId, thirdCheckoutSessionId]);
    }

    private static Product NewProduct(Guid id, Guid storeId, Guid categoryId, string name) => new()
    {
        Id = id,
        StoreId = storeId,
        CategoryId = categoryId,
        Name = $"{name} reservation product",
        Slug = $"{name.ToLowerInvariant()}-{id:N}",
        Description = "A product for stock reservation tests.",
        Sku = $"RSV-{id:N}",
        Price = 100m,
        VatCategory = "Standard",
        Status = "Approved",
        CreatedAt = DateTimeOffset.UtcNow,
        UpdatedAt = DateTimeOffset.UtcNow
    };

    private static InventoryItem NewInventory(Guid id, Guid productId, Guid storeId, int quantity) => new()
    {
        Id = id,
        ProductId = productId,
        StoreId = storeId,
        PhysicalQuantity = quantity,
        ReservedQuantity = 0,
        UpdatedAt = DateTimeOffset.UtcNow
    };

    private static CheckoutSession NewSession(Guid id, Guid customerId, DateTimeOffset now) => new()
    {
        Id = id,
        CustomerId = customerId,
        CartId = Guid.NewGuid(),
        CartSnapshot = "[]",
        QuoteTotals = "{}",
        Status = "Quoted",
        QuoteExpiresAt = now.AddMinutes(15),
        CreatedAt = now
    };

    private static StockReservationService CreateService(ShopZaDbContext db) =>
        new(db, TimeProvider.System, new StockReservationPolicy(TimeSpan.FromMinutes(15)));

    private static async Task<StockReservationResult> ReserveAsync(
        DbContextOptions<ShopZaDbContext> options,
        Guid sessionId,
        Guid customerId,
        IReadOnlyCollection<StockReservationRequestLine> lines)
    {
        await using var db = new ShopZaDbContext(options);
        return await CreateService(db).ReserveAsync(
            sessionId, customerId, lines, CancellationToken.None);
    }

    private static async Task<StockReservationResult> ReserveAfterStartAsync(
        Task<bool> start,
        DbContextOptions<ShopZaDbContext> options,
        Guid sessionId,
        Guid customerId,
        IReadOnlyCollection<StockReservationRequestLine> lines)
    {
        await start;
        return await ReserveAsync(options, sessionId, customerId, lines);
    }

    private static async Task<StockReservationResult> ReleaseAsync(
        DbContextOptions<ShopZaDbContext> options, Guid sessionId)
    {
        await using var db = new ShopZaDbContext(options);
        return await CreateService(db).ReleaseAsync(sessionId, CancellationToken.None);
    }

    private static async Task<StockReservationResult> ConvertAsync(
        DbContextOptions<ShopZaDbContext> options, Guid sessionId, Guid orderId)
    {
        await using var db = new ShopZaDbContext(options);
        return await CreateService(db).ConvertAsync(sessionId, orderId, CancellationToken.None);
    }

    private static async Task CleanupAsync(
        DbContextOptions<ShopZaDbContext> options, ReservationFixture fixture)
    {
        await using var db = new ShopZaDbContext(options);
        db.StockMovements.RemoveRange(db.StockMovements
            .Where(movement => fixture.InventoryItemIds.Contains(movement.InventoryItemId)));
        db.StockReservations.RemoveRange(db.StockReservations
            .Where(reservation => fixture.CheckoutSessionIds.Contains(reservation.CheckoutSessionId)));
        db.CheckoutSessions.RemoveRange(db.CheckoutSessions
            .Where(session => fixture.CheckoutSessionIds.Contains(session.Id)));
        db.InventoryItems.RemoveRange(db.InventoryItems
            .Where(item => fixture.InventoryItemIds.Contains(item.Id)));
        db.Products.RemoveRange(db.Products
            .Where(product => fixture.ProductIds.Contains(product.Id)));
        db.Stores.RemoveRange(db.Stores.Where(store => store.Id == fixture.StoreId));
        db.Vendors.RemoveRange(db.Vendors.Where(vendor => vendor.Id == fixture.VendorId));
        db.Categories.RemoveRange(db.Categories.Where(category => category.Id == fixture.CategoryId));
        db.Users.RemoveRange(db.Users.Where(user => user.Id == fixture.CustomerId));
        await db.SaveChangesAsync();
    }

    private sealed record ReservationFixture(
        Guid CustomerId,
        Guid VendorId,
        Guid StoreId,
        Guid CategoryId,
        Guid[] ProductIds,
        Guid[] InventoryItemIds,
        Guid[] CheckoutSessionIds)
    {
        public Guid AvailableInventoryItemId => InventoryItemIds[0];
        public Guid UnavailableInventoryItemId => InventoryItemIds[1];
        public Guid FirstCheckoutSessionId => CheckoutSessionIds[0];
        public Guid SecondCheckoutSessionId => CheckoutSessionIds[1];
        public Guid ThirdCheckoutSessionId => CheckoutSessionIds[2];
    }
}
