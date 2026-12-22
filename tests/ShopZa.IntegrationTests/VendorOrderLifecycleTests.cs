using Microsoft.EntityFrameworkCore;
using ShopZa.Application.Deliveries;
using ShopZa.Application.Vendors;
using ShopZa.Infrastructure.Deliveries;
using ShopZa.Infrastructure.Identity;
using ShopZa.Infrastructure.Persistence;
using ShopZa.Infrastructure.Vendors;
using ShopZa.Infrastructure.Orders;
using System.Text.Json;

namespace ShopZa.IntegrationTests;

[Collection("PostgreSql")]
public sealed class VendorOrderLifecycleTests
{
    [PostgreSqlFact]
    public async Task AdminMonitoringReturnsPersistedDataAndExcludesSensitiveFields()
    {
        var options = new DbContextOptionsBuilder<ShopZaDbContext>()
            .UseNpgsql(Environment.GetEnvironmentVariable("SHOPZA_TEST_CONNECTION")!).Options;
        var fixture = await SeedAsync(options);
        try
        {
            await using var db = new ShopZaDbContext(options);
            var order = await db.Orders.SingleAsync(o => o.Id == fixture.OrderId);
            order.DeliveryAddressSnapshot = """{"city":"Pretoria","street":"private street","phone":"private phone","email":"private email"}""";
            db.OrderItems.Add(new OrderItem
            {
                Id = Guid.NewGuid(), VendorOrderId = fixture.CollectionVendorOrderId,
                ProductId = Guid.NewGuid(), ProductNameSnapshot = "Snapshot item", SkuSnapshot = "SKU",
                Quantity = 2, UnitPrice = 50, LineTotal = 100, VatRate = 15, VatAmount = 13.04m
            });
            db.Payments.Add(new Payment
            {
                Id = Guid.NewGuid(), OrderId = fixture.OrderId, Provider = "Recorded provider",
                IdempotencyKey = Guid.NewGuid().ToString(), ProviderReference = null,
                HostedPaymentUrl = "https://private.example", Amount = 200, Status = "Pending",
                CreatedAt = DateTimeOffset.UtcNow, UpdatedAt = DateTimeOffset.UtcNow
            });
            db.OrderStatusHistory.Add(new OrderStatusHistory
            {
                Id = Guid.NewGuid(), OrderId = fixture.OrderId, NewStatus = "Processing",
                Reason = "private reason", CreatedAt = DateTimeOffset.UtcNow
            });
            await db.SaveChangesAsync();

            var service = new AdminOrderService(db);
            var actorId = Guid.NewGuid();
            var number = order.OrderNumber;
            var list = await service.ListAsync(actorId, 1, 1, "Processing", "Succeeded", number, CancellationToken.None);
            Assert.NotNull(list);
            Assert.Equal(1, list.TotalCount);
            Assert.Equal(fixture.OrderId, Assert.Single(list.Items).Id);
            Assert.Empty((await service.ListAsync(actorId, 1, 10, "Other", null, number, CancellationToken.None))!.Items);
            Assert.Empty((await service.ListAsync(actorId, 1, 10, null, "Other", number, CancellationToken.None))!.Items);
            Assert.Empty((await service.ListAsync(actorId, 2, 1, null, null, number, CancellationToken.None))!.Items);
            Assert.Null(await service.ListAsync(actorId, int.MaxValue, 100, null, null, null, CancellationToken.None));
            Assert.Null(await service.GetAsync(actorId, Guid.NewGuid(), CancellationToken.None));
            var detail = await service.GetAsync(actorId, fixture.OrderId, CancellationToken.None);
            Assert.NotNull(detail);
            Assert.Equal("Pretoria", detail.DeliveryCity);
            Assert.Equal("Processing", detail.OrderStatus);
            Assert.Equal(2, detail.VendorOrders.Count);
            Assert.Equal("Snapshot item", Assert.Single(detail.VendorOrders.Single(v => v.Id == fixture.CollectionVendorOrderId).Items).ProductName);
            Assert.Equal(3, detail.History.Count);
            Assert.Equal("Recorded provider", Assert.Single(detail.Payments).Provider);
            Assert.Null(detail.Payments[0].ProviderReference);
            var json = JsonSerializer.Serialize(detail);
            Assert.DoesNotContain("private", json);
            Assert.DoesNotContain("Commission", json);
            Assert.DoesNotContain("Idempotency", json);
            var accessEvents = await db.AdminSecurityEvents.AsNoTracking()
                .Where(e => e.TargetId == fixture.OrderId && e.Event == "AdministratorOrderViewed")
                .ToListAsync();
            Assert.True(accessEvents.Count >= 2);
            Assert.All(accessEvents, e => Assert.Equal(actorId, e.ActorId));
        }
        finally
        {
            await using (var db = new ShopZaDbContext(options))
            {
                db.Payments.RemoveRange(db.Payments.Where(p => p.OrderId == fixture.OrderId));
                db.AdminSecurityEvents.RemoveRange(db.AdminSecurityEvents.Where(e => e.TargetId == fixture.OrderId));
                await db.SaveChangesAsync();
            }
            await CleanupAsync(options, fixture);
        }
    }

    [PostgreSqlFact]
    public async Task VerifiedDeliveryUpdatesAdvanceCourierOrdersAndAreIdempotent()
    {
        var connectionString = Environment.GetEnvironmentVariable("SHOPZA_TEST_CONNECTION")
            ?? throw new InvalidOperationException("SHOPZA_TEST_CONNECTION is required for this test.");
        var options = new DbContextOptionsBuilder<ShopZaDbContext>()
            .UseNpgsql(connectionString)
            .Options;
        var fixture = await SeedAsync(options, courierStatus: "ReadyForCollection");

        try
        {
            await using (var db = new ShopZaDbContext(options))
            {
                var service = new DeliveryStatusService(db, TimeProvider.System);
                Assert.Equal(DeliveryStatusFailure.InvalidRequest,
                    (await service.ApplyVerifiedUpdateAsync(
                        Guid.Empty, VerifiedDeliveryUpdate.CourierCollected,
                        CancellationToken.None)).Failure);
                Assert.Equal(DeliveryStatusFailure.InvalidState,
                    (await service.ApplyVerifiedUpdateAsync(
                        fixture.CollectionVendorOrderId, VerifiedDeliveryUpdate.CourierCollected,
                        CancellationToken.None)).Failure);
                Assert.Equal(DeliveryStatusFailure.InvalidState,
                    (await service.ApplyVerifiedUpdateAsync(
                        fixture.CourierVendorOrderId, VerifiedDeliveryUpdate.Delivered,
                        CancellationToken.None)).Failure);

                Assert.Null((await service.ApplyVerifiedUpdateAsync(
                    fixture.CourierVendorOrderId, VerifiedDeliveryUpdate.CourierCollected,
                    CancellationToken.None)).Failure);
                Assert.Null((await service.ApplyVerifiedUpdateAsync(
                    fixture.CourierVendorOrderId, VerifiedDeliveryUpdate.CourierCollected,
                    CancellationToken.None)).Failure);
                Assert.Null((await service.ApplyVerifiedUpdateAsync(
                    fixture.CourierVendorOrderId, VerifiedDeliveryUpdate.OutForDelivery,
                    CancellationToken.None)).Failure);
                Assert.Null((await service.ApplyVerifiedUpdateAsync(
                    fixture.CourierVendorOrderId, VerifiedDeliveryUpdate.Delivered,
                    CancellationToken.None)).Failure);
                Assert.Null((await service.ApplyVerifiedUpdateAsync(
                    fixture.CourierVendorOrderId, VerifiedDeliveryUpdate.Delivered,
                    CancellationToken.None)).Failure);
                Assert.Equal(DeliveryStatusFailure.InvalidState,
                    (await service.ApplyVerifiedUpdateAsync(
                        fixture.CourierVendorOrderId, VerifiedDeliveryUpdate.DeliveryFailed,
                        CancellationToken.None)).Failure);
            }

            await using (var verify = new ShopZaDbContext(options))
            {
                Assert.Equal("Delivered", await verify.VendorOrders
                    .Where(item => item.Id == fixture.CourierVendorOrderId)
                    .Select(item => item.Status).SingleAsync());
                Assert.Equal("AwaitingVendorAcceptance", await verify.VendorOrders
                    .Where(item => item.Id == fixture.CollectionVendorOrderId)
                    .Select(item => item.Status).SingleAsync());
                Assert.Equal(5, await verify.OrderStatusHistory
                    .CountAsync(item => item.VendorOrderId == fixture.CourierVendorOrderId ||
                        item.VendorOrderId == fixture.CollectionVendorOrderId));
                Assert.Equal(3, await verify.OrderStatusHistory
                    .CountAsync(item => item.VendorOrderId == fixture.CourierVendorOrderId &&
                        item.ChangedBy == null));
                var outboxMessages = await verify.OutboxMessages
                    .Where(item => item.Type == "VendorOrderStatusChanged")
                    .ToListAsync();
                Assert.Equal(3, outboxMessages.Count(item =>
                    item.Payload.Contains(fixture.CourierVendorOrderId.ToString())));
            }
        }
        finally
        {
            await CleanupAsync(options, fixture);
        }
    }

    [PostgreSqlFact]
    public async Task VerifiedDeliveryFailureIsRecordedForCourierOrders()
    {
        var connectionString = Environment.GetEnvironmentVariable("SHOPZA_TEST_CONNECTION")
            ?? throw new InvalidOperationException("SHOPZA_TEST_CONNECTION is required for this test.");
        var options = new DbContextOptionsBuilder<ShopZaDbContext>()
            .UseNpgsql(connectionString)
            .Options;
        var fixture = await SeedAsync(options, courierStatus: "ReadyForCollection");

        try
        {
            await using (var db = new ShopZaDbContext(options))
            {
                var service = new DeliveryStatusService(db, TimeProvider.System);
                Assert.Null((await service.ApplyVerifiedUpdateAsync(
                    fixture.CourierVendorOrderId, VerifiedDeliveryUpdate.CourierCollected,
                    CancellationToken.None)).Failure);
                Assert.Null((await service.ApplyVerifiedUpdateAsync(
                    fixture.CourierVendorOrderId, VerifiedDeliveryUpdate.OutForDelivery,
                    CancellationToken.None)).Failure);
                Assert.Null((await service.ApplyVerifiedUpdateAsync(
                    fixture.CourierVendorOrderId, VerifiedDeliveryUpdate.DeliveryFailed,
                    CancellationToken.None)).Failure);
            }

            await using var verify = new ShopZaDbContext(options);
            Assert.Equal("DeliveryFailed", await verify.VendorOrders
                .Where(item => item.Id == fixture.CourierVendorOrderId)
                .Select(item => item.Status).SingleAsync());
            Assert.Equal(3, await verify.OrderStatusHistory
                .CountAsync(item => item.VendorOrderId == fixture.CourierVendorOrderId &&
                    item.ChangedBy == null));
        }
        finally
        {
            await CleanupAsync(options, fixture);
        }
    }

    [PostgreSqlFact]
    public async Task VendorsCanAdvanceOnlyTheirOwnOrdersThroughAllowedTransitions()
    {
        var connectionString = Environment.GetEnvironmentVariable("SHOPZA_TEST_CONNECTION")
            ?? throw new InvalidOperationException("SHOPZA_TEST_CONNECTION is required for this test.");
        var options = new DbContextOptionsBuilder<ShopZaDbContext>()
            .UseNpgsql(connectionString)
            .Options;
        var fixture = await SeedAsync(options);

        try
        {
            await using (var db = new ShopZaDbContext(options))
            {
                var service = new VendorOrderService(db, TimeProvider.System);
                var list = await service.ListAsync(
                    fixture.FirstVendorUserId, null, 1, 10, CancellationToken.None);
                Assert.Null(list.Failure);
                Assert.Equal(1, list.Orders!.TotalCount);
                Assert.Equal(fixture.CollectionVendorOrderId, list.Orders.Items[0].VendorOrderId);
                Assert.Equal(VendorOrderFailure.InvalidRequest,
                    (await service.ListAsync(
                        fixture.FirstVendorUserId, null, int.MaxValue, 100,
                        CancellationToken.None)).Failure);

                Assert.Null(await service.GetAsync(
                    fixture.SecondVendorUserId,
                    fixture.CollectionVendorOrderId,
                    CancellationToken.None));

                var accepted = await service.AcceptAsync(
                    fixture.FirstVendorUserId, fixture.CollectionVendorOrderId, CancellationToken.None);
                Assert.Null(accepted.Failure);
                Assert.Equal(VendorOrderFailure.InvalidState,
                    (await service.AcceptAsync(
                        fixture.FirstVendorUserId, fixture.CollectionVendorOrderId,
                        CancellationToken.None)).Failure);

                Assert.Null((await service.StartPreparingAsync(
                    fixture.FirstVendorUserId, fixture.CollectionVendorOrderId,
                    CancellationToken.None)).Failure);
                Assert.Null((await service.MarkReadyAsync(
                    fixture.FirstVendorUserId, fixture.CollectionVendorOrderId,
                    CancellationToken.None)).Failure);
                Assert.Null((await service.MarkCollectedAsync(
                    fixture.FirstVendorUserId, fixture.CollectionVendorOrderId,
                    CancellationToken.None)).Failure);

                Assert.Null((await service.AcceptAsync(
                    fixture.SecondVendorUserId, fixture.CourierVendorOrderId,
                    CancellationToken.None)).Failure);
                Assert.Null((await service.StartPreparingAsync(
                    fixture.SecondVendorUserId, fixture.CourierVendorOrderId,
                    CancellationToken.None)).Failure);
                Assert.Null((await service.MarkReadyAsync(
                    fixture.SecondVendorUserId, fixture.CourierVendorOrderId,
                    CancellationToken.None)).Failure);
                Assert.Equal(VendorOrderFailure.InvalidState,
                    (await service.MarkCollectedAsync(
                        fixture.SecondVendorUserId, fixture.CourierVendorOrderId,
                        CancellationToken.None)).Failure);

                Assert.Equal(VendorOrderFailure.InvalidReason,
                    (await service.RejectAsync(
                        fixture.SecondVendorUserId, fixture.CourierVendorOrderId,
                        null, CancellationToken.None)).Failure);
                Assert.Equal(VendorOrderFailure.InvalidReason,
                    (await service.RejectAsync(
                        fixture.SecondVendorUserId, fixture.CourierVendorOrderId,
                        "No stock", CancellationToken.None)).Failure);
            }

            await using (var verify = new ShopZaDbContext(options))
            {
                Assert.Equal("Collected", await verify.VendorOrders
                    .Where(item => item.Id == fixture.CollectionVendorOrderId)
                    .Select(item => item.Status).SingleAsync());
                Assert.Equal("ReadyForCollection", await verify.VendorOrders
                    .Where(item => item.Id == fixture.CourierVendorOrderId)
                    .Select(item => item.Status).SingleAsync());
                Assert.Equal(9, await verify.OrderStatusHistory
                    .CountAsync(item => item.VendorOrderId == fixture.CollectionVendorOrderId ||
                        item.VendorOrderId == fixture.CourierVendorOrderId));
                var outboxMessages = await verify.OutboxMessages
                    .Where(item => item.Type == "VendorOrderStatusChanged")
                    .ToListAsync();
                Assert.Equal(7, outboxMessages.Count(item =>
                    item.Payload.Contains(fixture.CollectionVendorOrderId.ToString()) ||
                    item.Payload.Contains(fixture.CourierVendorOrderId.ToString())));
            }
        }
        finally
        {
            await CleanupAsync(options, fixture);
        }
    }

    private static async Task<VendorOrderFixture> SeedAsync(
        DbContextOptions<ShopZaDbContext> options,
        string courierStatus = "AwaitingVendorAcceptance")
    {
        await using var db = new ShopZaDbContext(options);
        await db.Database.MigrateAsync();
        var now = DateTimeOffset.UtcNow;
        var firstVendorId = Guid.CreateVersion7();
        var secondVendorId = Guid.CreateVersion7();
        var firstUserId = Guid.CreateVersion7();
        var secondUserId = Guid.CreateVersion7();
        var firstStoreId = Guid.CreateVersion7();
        var secondStoreId = Guid.CreateVersion7();
        var orderId = Guid.CreateVersion7();
        var collectionVendorOrderId = Guid.CreateVersion7();
        var courierVendorOrderId = Guid.CreateVersion7();

        db.Users.AddRange(NewUser(firstUserId), NewUser(secondUserId));
        db.Vendors.AddRange(NewVendor(firstVendorId), NewVendor(secondVendorId));
        db.VendorUsers.AddRange(
            NewVendorUser(firstVendorId, firstUserId),
            NewVendorUser(secondVendorId, secondUserId));
        db.Stores.AddRange(
            NewStore(firstStoreId, firstVendorId),
            NewStore(secondStoreId, secondVendorId));
        db.Orders.Add(new Order
        {
            Id = orderId,
            CheckoutSessionId = Guid.CreateVersion7(),
            OrderNumber = $"SZ-{orderId:N}",
            CustomerId = Guid.CreateVersion7(),
            Subtotal = 200m,
            GrandTotal = 200m,
            Currency = "ZAR",
            PaymentStatus = "Succeeded",
            OrderStatus = "Processing",
            CreatedAt = now,
            UpdatedAt = now
        });
        db.VendorOrders.AddRange(
            NewVendorOrder(collectionVendorOrderId, orderId, firstVendorId, firstStoreId,
                "SZ-TEST-A", "StoreCollection", now),
            NewVendorOrder(courierVendorOrderId, orderId, secondVendorId, secondStoreId,
                "SZ-TEST-B", "Courier", now, courierStatus));
        db.OrderStatusHistory.AddRange(
            NewHistory(collectionVendorOrderId, firstUserId, now),
            NewHistory(courierVendorOrderId, secondUserId, now, courierStatus));
        await db.SaveChangesAsync();

        return new VendorOrderFixture(
            firstVendorId, secondVendorId, firstUserId, secondUserId,
            firstStoreId, secondStoreId, orderId, collectionVendorOrderId, courierVendorOrderId);
    }

    private static ShopZaUser NewUser(Guid id) => new()
    {
        Id = id,
        UserName = $"{id:N}@example.test",
        NormalizedUserName = $"{id:N}@EXAMPLE.TEST",
        Email = $"{id:N}@example.test",
        NormalizedEmail = $"{id:N}@EXAMPLE.TEST",
        FirstName = "Vendor",
        LastName = "Test",
        Status = "Active",
        CreatedAt = DateTimeOffset.UtcNow,
        UpdatedAt = DateTimeOffset.UtcNow
    };

    private static Vendor NewVendor(Guid id) => new()
    {
        Id = id,
        BusinessName = "Order Lifecycle Test",
        TradingName = "Order Lifecycle Test",
        RegistrationNumber = $"LIFE-{id:N}",
        BusinessType = "Company",
        ContactPerson = "Test Owner",
        Email = $"{id:N}@example.test",
        PhoneNumber = "+27115550100",
        City = "Johannesburg",
        Province = "Gauteng",
        Status = "Approved",
        VerificationStatus = "Verified",
        AgreementVersion = "1",
        CreatedAt = DateTimeOffset.UtcNow,
        UpdatedAt = DateTimeOffset.UtcNow
    };

    private static VendorUser NewVendorUser(Guid vendorId, Guid userId) => new()
    {
        Id = Guid.CreateVersion7(),
        VendorId = vendorId,
        UserId = userId,
        Role = "Owner",
        Status = "Active"
    };

    private static Store NewStore(Guid id, Guid vendorId) => new()
    {
        Id = id,
        VendorId = vendorId,
        Name = "Lifecycle Store",
        Slug = $"lifecycle-{id:N}",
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

    private static VendorOrder NewVendorOrder(
        Guid id, Guid orderId, Guid vendorId, Guid storeId,
        string number, string deliveryMethod, DateTimeOffset now,
        string status = "AwaitingVendorAcceptance") => new()
    {
        Id = id,
        OrderId = orderId,
        VendorId = vendorId,
        StoreId = storeId,
        VendorOrderNumber = number,
        Subtotal = 100m,
        DeliveryFee = 0m,
        DeliveryMethod = deliveryMethod,
        Status = status,
        CreatedAt = now,
        UpdatedAt = now
    };

    private static OrderStatusHistory NewHistory(
        Guid vendorOrderId, Guid userId, DateTimeOffset now,
        string status = "AwaitingVendorAcceptance") => new()
    {
        Id = Guid.CreateVersion7(),
        VendorOrderId = vendorOrderId,
        PreviousStatus = null,
        NewStatus = status,
        ChangedBy = userId,
        CreatedAt = now
    };

    private static async Task CleanupAsync(
        DbContextOptions<ShopZaDbContext> options, VendorOrderFixture fixture)
    {
        await using var db = new ShopZaDbContext(options);
        var vendorOrderIds = new[] { fixture.CollectionVendorOrderId, fixture.CourierVendorOrderId };
        db.OrderStatusHistory.RemoveRange(db.OrderStatusHistory
            .Where(item => item.VendorOrderId != null && vendorOrderIds.Contains(item.VendorOrderId.Value)));
        db.OrderItems.RemoveRange(db.OrderItems
            .Where(item => vendorOrderIds.Contains(item.VendorOrderId)));
        db.VendorOrders.RemoveRange(db.VendorOrders.Where(item => vendorOrderIds.Contains(item.Id)));
        db.Orders.RemoveRange(db.Orders.Where(item => item.Id == fixture.OrderId));
        var outboxMessages = await db.OutboxMessages
            .Where(item => item.Type == "VendorOrderStatusChanged")
            .ToListAsync();
        db.OutboxMessages.RemoveRange(outboxMessages.Where(item =>
            item.Payload.Contains(fixture.CollectionVendorOrderId.ToString()) ||
            item.Payload.Contains(fixture.CourierVendorOrderId.ToString())));
        db.Stores.RemoveRange(db.Stores
            .Where(item => item.Id == fixture.FirstStoreId || item.Id == fixture.SecondStoreId));
        db.VendorUsers.RemoveRange(db.VendorUsers
            .Where(item => item.VendorId == fixture.FirstVendorId || item.VendorId == fixture.SecondVendorId));
        db.Vendors.RemoveRange(db.Vendors
            .Where(item => item.Id == fixture.FirstVendorId || item.Id == fixture.SecondVendorId));
        db.Users.RemoveRange(db.Users
            .Where(item => item.Id == fixture.FirstVendorUserId || item.Id == fixture.SecondVendorUserId));
        await db.SaveChangesAsync();
    }

    private sealed record VendorOrderFixture(
        Guid FirstVendorId,
        Guid SecondVendorId,
        Guid FirstVendorUserId,
        Guid SecondVendorUserId,
        Guid FirstStoreId,
        Guid SecondStoreId,
        Guid OrderId,
        Guid CollectionVendorOrderId,
        Guid CourierVendorOrderId);
}
