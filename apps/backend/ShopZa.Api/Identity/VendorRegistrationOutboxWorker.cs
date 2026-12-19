using System.Buffers.Text;
using System.Net.Mail;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using ShopZa.Application.Identity;
using ShopZa.Infrastructure.Identity;
using ShopZa.Infrastructure.Persistence;

namespace ShopZa.Api.Identity;

public sealed class VendorRegistrationOutboxWorker(
    IServiceScopeFactory scopes,
    VendorRegistrationSettings settings,
    ILogger<VendorRegistrationOutboxWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                if (settings.Policy is not null) await ProcessNextAsync(settings.Policy, stoppingToken);
            }
            catch (NpgsqlException exception)
            {
                logger.LogError("Vendor verification outbox database failure: {ErrorType}", exception.GetType().Name);
            }
            catch (DbUpdateException exception)
            {
                logger.LogError("Vendor verification outbox database failure: {ErrorType}", exception.GetType().Name);
            }
            await Task.Delay(TimeSpan.FromSeconds(10), stoppingToken);
        }
    }

    private async Task ProcessNextAsync(VendorRegistrationPolicy policy, CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ShopZaDbContext>();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ShopZaUser>>();
        var sender = scope.ServiceProvider.GetRequiredService<IVendorRegistrationEmailSender>();
        var protection = scope.ServiceProvider.GetRequiredService<IDataProtectionProvider>();
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var type = VendorRegistrationService.MessageType;
        var now = DateTimeOffset.UtcNow;
        var message = (await db.OutboxMessages.FromSqlInterpolated($"""
            SELECT * FROM platform."OutboxMessages"
            WHERE "ProcessedAt" IS NULL AND "Type" = {type}
              AND ("NextAttemptAt" IS NULL OR "NextAttemptAt" <= {now})
            ORDER BY "CreatedAt" LIMIT 1 FOR UPDATE SKIP LOCKED
            """).ToListAsync(cancellationToken)).SingleOrDefault();
        if (message is null) return;
        var payload = JsonSerializer.Deserialize<VendorRegistrationMessage>(message.Payload)
            ?? throw new InvalidOperationException("Invalid vendor verification outbox payload.");
        var token = protection.CreateProtector(VendorRegistrationService.ProtectionPurpose).Unprotect(payload.ProtectedToken);
        var user = await users.FindByIdAsync(payload.UserId.ToString());
        message.Attempts++;
        if (user is not null && user.Status == "Active" && !user.EmailConfirmed &&
            await db.VendorRegistrations.AnyAsync(registration => registration.UserId == user.Id, cancellationToken) &&
            await users.VerifyUserTokenAsync(user, VendorRegistrationService.TokenProvider, VendorRegistrationService.TokenPurpose, token))
        {
            var encoded = Base64Url.EncodeToString(Encoding.UTF8.GetBytes(token));
            var link = new Uri(policy.Origin, $"/register/verify#id={user.Id:N}&token={encoded}").AbsoluteUri;
            try
            {
                await sender.SendAsync(user.Email ?? throw new InvalidOperationException("User email is missing."),
                    link, cancellationToken);
            }
            catch (SmtpException exception)
            {
                logger.LogError("Vendor verification delivery failed for outbox message {MessageId}: {ErrorType}",
                    message.Id, exception.GetType().Name);
                message.NextAttemptAt = DateTimeOffset.UtcNow.AddMinutes(1);
                await db.SaveChangesAsync(cancellationToken);
                await transaction.CommitAsync(cancellationToken);
                return;
            }
        }
        message.Payload = JsonSerializer.Serialize(new { payload.UserId });
        message.ProcessedAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }
}
