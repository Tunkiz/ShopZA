using System.Net.Mail;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using ShopZa.Application.Identity;
using ShopZa.Infrastructure.Identity;
using ShopZa.Infrastructure.Persistence;

namespace ShopZa.Api.Identity;

public sealed class VerificationOutboxWorker(
    IServiceScopeFactory scopeFactory,
    ILogger<VerificationOutboxWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await ProcessNextAsync(stoppingToken);
            }
            catch (NpgsqlException exception)
            {
                logger.LogError("Verification outbox database failure: {ErrorType}", exception.GetType().Name);
            }
            catch (DbUpdateException exception)
            {
                logger.LogError("Verification outbox database failure: {ErrorType}", exception.GetType().Name);
            }
            await Task.Delay(TimeSpan.FromSeconds(10), stoppingToken);
        }
    }

    private async Task ProcessNextAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var configuration = scope.ServiceProvider.GetRequiredService<IConfiguration>();
        if (string.IsNullOrWhiteSpace(configuration.GetConnectionString("ShopZa")))
        {
            logger.LogError("Verification outbox database connection is not configured.");
            return;
        }
        var db = scope.ServiceProvider.GetRequiredService<ShopZaDbContext>();
        var sender = scope.ServiceProvider.GetRequiredService<IVerificationEmailSender>();
        var codes = scope.ServiceProvider.GetRequiredService<NumericVerificationCodes>();
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var type = RegistrationService.VerificationMessageType;
        var now = DateTimeOffset.UtcNow;
        var messages = await db.OutboxMessages.FromSqlInterpolated($"""
            SELECT * FROM platform."OutboxMessages"
            WHERE "ProcessedAt" IS NULL AND "Type" = {type}
              AND ("NextAttemptAt" IS NULL OR "NextAttemptAt" <= {now})
            ORDER BY "CreatedAt"
            LIMIT 1 FOR UPDATE SKIP LOCKED
            """).ToListAsync(cancellationToken);
        var message = messages.SingleOrDefault();
        if (message is null)
            return;

        var payload = JsonSerializer.Deserialize<VerificationMessage>(message.Payload)
            ?? throw new InvalidOperationException("Invalid verification outbox payload.");
        var existing = (await db.EmailVerifications.FromSqlInterpolated($"""
            SELECT * FROM identity."EmailVerifications" WHERE "UserId" = {payload.UserId} FOR UPDATE
            """).ToListAsync(cancellationToken)).SingleOrDefault();
        var user = (await db.Users.FromSqlInterpolated($"""
            SELECT * FROM identity."Users" WHERE "Id" = {payload.UserId} FOR UPDATE
            """).ToListAsync(cancellationToken)).SingleOrDefault();
        now = DateTimeOffset.UtcNow;
        if (user is not null && !user.EmailConfirmed)
        {
            // Retry in lock order if a code appeared while waiting for the user lock.
            if (existing is null && await db.EmailVerifications.AsNoTracking()
                    .AnyAsync(code => code.UserId == user.Id, cancellationToken))
                return;
            if (existing is not null && (existing.UsedAt.HasValue || existing.ExpiresAt <= now))
            {
                db.EmailVerifications.Remove(existing);
                await db.SaveChangesAsync(cancellationToken);
                existing = null;
            }
            if (existing is null)
            {
                var inserted = false;
                for (var attempt = 0; attempt < 10 && !inserted; attempt++)
                {
                    var code = NumericVerificationCodes.Generate();
                    var hash = codes.Hash(code);
                    var protectedCode = codes.Protect(code);
                    var expiry = now.AddMinutes(15);
                    inserted = await db.Database.ExecuteSqlInterpolatedAsync($"""
                        INSERT INTO identity."EmailVerifications" ("UserId", "CodeHash", "ProtectedCode", "ExpiresAt")
                        VALUES ({user.Id}, {hash}, {protectedCode}, {expiry})
                        ON CONFLICT DO NOTHING
                        """, cancellationToken) == 1;
                }
                if (!inserted)
                    throw new InvalidOperationException("Could not allocate a unique verification code.");
            }
            else
            {
                existing.ExpiresAt = now.AddMinutes(15);
                await db.SaveChangesAsync(cancellationToken);
            }
        }
        await transaction.CommitAsync(cancellationToken);

        // The code must be committed before SMTP: delivery may succeed even if SMTP reports failure.
        await using var deliveryTransaction = await db.Database.BeginTransactionAsync(cancellationToken);
        db.ChangeTracker.Clear();
        messages = await db.OutboxMessages.FromSqlInterpolated($"""
            SELECT * FROM platform."OutboxMessages"
            WHERE "Id" = {message.Id} AND "ProcessedAt" IS NULL
            FOR UPDATE SKIP LOCKED
            """).ToListAsync(cancellationToken);
        message = messages.SingleOrDefault();
        if (message is null)
            return;
        var storedCode = (await db.EmailVerifications.FromSqlInterpolated($"""
            SELECT * FROM identity."EmailVerifications" WHERE "UserId" = {payload.UserId} FOR UPDATE
            """).ToListAsync(cancellationToken)).SingleOrDefault();
        user = (await db.Users.FromSqlInterpolated($"""
            SELECT * FROM identity."Users" WHERE "Id" = {payload.UserId} FOR UPDATE
            """).ToListAsync(cancellationToken)).SingleOrDefault();
        message.Attempts++;
        if (user is not null && !user.EmailConfirmed)
        {
            if (storedCode is not null && !storedCode.UsedAt.HasValue && storedCode.ExpiresAt > DateTimeOffset.UtcNow)
            {
                var verificationCode = codes.Unprotect(storedCode.ProtectedCode);
                try
                {
                    await sender.SendAsync(user.Email ?? throw new InvalidOperationException("User email is missing."),
                        verificationCode, cancellationToken);
                }
                catch (SmtpException exception)
                {
                    logger.LogError("Verification email delivery failed for outbox message {MessageId}: {ErrorType}",
                        message.Id, exception.GetType().Name);
                    message.NextAttemptAt = DateTimeOffset.UtcNow.AddMinutes(1);
                    await db.SaveChangesAsync(cancellationToken);
                    await deliveryTransaction.CommitAsync(cancellationToken);
                    return;
                }
            }
            else
            {
                message.NextAttemptAt = DateTimeOffset.UtcNow;
                await db.SaveChangesAsync(cancellationToken);
                await deliveryTransaction.CommitAsync(cancellationToken);
                return;
            }
        }

        message.ProcessedAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(cancellationToken);
        await deliveryTransaction.CommitAsync(cancellationToken);
    }
}
