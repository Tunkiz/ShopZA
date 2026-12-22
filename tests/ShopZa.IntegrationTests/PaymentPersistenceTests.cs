using Microsoft.EntityFrameworkCore;
using ShopZa.Infrastructure.Persistence;

namespace ShopZa.IntegrationTests;

[Collection("PostgreSql")]
public sealed class PaymentPersistenceTests
{
    [PostgreSqlFact]
    public async Task PaymentsAndWebhookEventsPersistWithIdempotencyConstraints()
    {
        var connectionString = Environment.GetEnvironmentVariable("SHOPZA_TEST_CONNECTION")
            ?? throw new InvalidOperationException("SHOPZA_TEST_CONNECTION is required for this test.");
        var options = new DbContextOptionsBuilder<ShopZaDbContext>()
            .UseNpgsql(connectionString)
            .Options;
        var id = Guid.CreateVersion7();
        var order = new Order
        {
            Id = Guid.CreateVersion7(),
            CheckoutSessionId = Guid.CreateVersion7(),
            OrderNumber = $"SZ-{id:N}",
            CustomerId = Guid.CreateVersion7(),
            Subtotal = 100m,
            GrandTotal = 100m,
            Currency = "ZAR",
            PaymentStatus = "Pending",
            OrderStatus = "PendingPayment",
            CreatedAt = DateTimeOffset.UtcNow,
            UpdatedAt = DateTimeOffset.UtcNow
        };
        var payment = new Payment
        {
            Id = Guid.CreateVersion7(),
            OrderId = order.Id,
            Provider = "TestProvider",
            IdempotencyKey = $"payment-{id:N}",
            Amount = 100m,
            Currency = "ZAR",
            Status = "Pending",
            CreatedAt = DateTimeOffset.UtcNow,
            UpdatedAt = DateTimeOffset.UtcNow
        };
        var webhookEvent = new WebhookEvent
        {
            Id = Guid.CreateVersion7(),
            Provider = "TestProvider",
            ProviderEventId = $"event-{id:N}",
            PayloadHash = $"hash-{id:N}",
            EventType = "payment.succeeded",
            Payload = """{"event":"payment.succeeded"}""",
            ReceivedAt = DateTimeOffset.UtcNow
        };
        var hashOnlyWebhookEvent = new WebhookEvent
        {
            Id = Guid.CreateVersion7(),
            Provider = "TestProvider",
            PayloadHash = $"hash-only-{id:N}",
            EventType = "payment.failed",
            Payload = """{"event":"payment.failed"}""",
            ReceivedAt = DateTimeOffset.UtcNow
        };

        await using (var db = new ShopZaDbContext(options))
        {
            await db.Database.MigrateAsync();
            db.Orders.Add(order);
            db.Payments.Add(payment);
            db.WebhookEvents.AddRange(webhookEvent, hashOnlyWebhookEvent);
            await db.SaveChangesAsync();
        }

        try
        {
            await using (var duplicatePaymentDb = new ShopZaDbContext(options))
            {
                duplicatePaymentDb.Payments.Add(new Payment
                {
                    Id = Guid.CreateVersion7(),
                    OrderId = order.Id,
                    Provider = "TestProvider",
                    IdempotencyKey = payment.IdempotencyKey,
                    Amount = 100m,
                    Currency = "ZAR",
                    Status = "Pending",
                    CreatedAt = DateTimeOffset.UtcNow,
                    UpdatedAt = DateTimeOffset.UtcNow
                });
                await Assert.ThrowsAsync<DbUpdateException>(
                    () => duplicatePaymentDb.SaveChangesAsync());
            }

            await using (var duplicateEventIdDb = new ShopZaDbContext(options))
            {
                duplicateEventIdDb.WebhookEvents.Add(new WebhookEvent
                {
                    Id = Guid.CreateVersion7(),
                    Provider = webhookEvent.Provider,
                    ProviderEventId = webhookEvent.ProviderEventId,
                    PayloadHash = $"different-hash-{id:N}",
                    EventType = webhookEvent.EventType,
                    Payload = webhookEvent.Payload,
                    ReceivedAt = DateTimeOffset.UtcNow
                });
                await Assert.ThrowsAsync<DbUpdateException>(
                    () => duplicateEventIdDb.SaveChangesAsync());
            }

            await using (var duplicateHashDb = new ShopZaDbContext(options))
            {
                duplicateHashDb.WebhookEvents.Add(new WebhookEvent
                {
                    Id = Guid.CreateVersion7(),
                    Provider = hashOnlyWebhookEvent.Provider,
                    PayloadHash = hashOnlyWebhookEvent.PayloadHash,
                    EventType = hashOnlyWebhookEvent.EventType,
                    Payload = hashOnlyWebhookEvent.Payload,
                    ReceivedAt = DateTimeOffset.UtcNow
                });
                await Assert.ThrowsAsync<DbUpdateException>(
                    () => duplicateHashDb.SaveChangesAsync());
            }
        }
        finally
        {
            await using var cleanup = new ShopZaDbContext(options);
            cleanup.WebhookEvents.RemoveRange(cleanup.WebhookEvents
                .Where(item => item.Provider == "TestProvider" &&
                    (item.ProviderEventId == webhookEvent.ProviderEventId ||
                     item.PayloadHash == hashOnlyWebhookEvent.PayloadHash)));
            cleanup.Payments.RemoveRange(cleanup.Payments
                .Where(item => item.IdempotencyKey == payment.IdempotencyKey));
            cleanup.Orders.Remove(order);
            await cleanup.SaveChangesAsync();
        }
    }
}
