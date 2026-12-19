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

public sealed class PasswordResetOutboxWorker(
    IServiceScopeFactory scopes,
    PasswordResetSettings settings,
    VendorPasswordResetSettings vendorSettings,
    VendorAuthenticationSettings vendorAuthentication,
    ILogger<PasswordResetOutboxWorker> logger) : BackgroundService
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
                logger.LogError("Password reset outbox database failure: {ErrorType}", exception.GetType().Name);
            }
            catch (DbUpdateException exception)
            {
                logger.LogError("Password reset outbox database failure: {ErrorType}", exception.GetType().Name);
            }
            await Task.Delay(TimeSpan.FromSeconds(10), stoppingToken);
        }
    }

    private async Task ProcessNextAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        var configuration = scope.ServiceProvider.GetRequiredService<IConfiguration>();
        if (string.IsNullOrWhiteSpace(configuration.GetConnectionString("ShopZa")))
        {
            logger.LogError("Password reset outbox database connection is not configured.");
            return;
        }
        var db = scope.ServiceProvider.GetRequiredService<ShopZaDbContext>();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ShopZaUser>>();
        var sender = scope.ServiceProvider.GetRequiredService<IPasswordResetEmailSender>();
        var protection = scope.ServiceProvider.GetRequiredService<IDataProtectionProvider>();
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var now = DateTimeOffset.UtcNow;
        var type = PasswordResetService.MessageType;
        var vendorType = vendorSettings.Enabled && vendorAuthentication.PasswordOnlyEnabled
            ? PasswordResetService.VendorMessageType : type;
        var messages = await db.OutboxMessages.FromSqlInterpolated($"""
            SELECT * FROM platform."OutboxMessages"
            WHERE "ProcessedAt" IS NULL AND "Type" IN ({type}, {vendorType})
              AND ("NextAttemptAt" IS NULL OR "NextAttemptAt" <= {now})
            ORDER BY "CreatedAt"
            LIMIT 1 FOR UPDATE SKIP LOCKED
            """).ToListAsync(cancellationToken);
        var message = messages.SingleOrDefault();
        if (message is null)
            return;

        var payload = JsonSerializer.Deserialize<PasswordResetMessage>(message.Payload)
            ?? throw new InvalidOperationException("Invalid password reset outbox payload.");
        var vendor = message.Type == PasswordResetService.VendorMessageType;
        var token = protection.CreateProtector(vendor ? PasswordResetService.VendorProtectionPurpose :
            PasswordResetService.ProtectionPurpose).Unprotect(payload.ProtectedToken);
        var user = await users.FindByIdAsync(payload.UserId.ToString());
        message.Attempts++;
        if (user is not null && (vendor ? await PasswordResetService.IsVendorEligibleAsync(users, user) :
                await CustomerEligibility.IsEligibleAsync(users, user)) &&
            await users.VerifyUserTokenAsync(user, users.Options.Tokens.PasswordResetTokenProvider, "ResetPassword", token))
        {
            var encoded = Base64Url.EncodeToString(Encoding.UTF8.GetBytes(token));
            var origin = vendor ? vendorSettings.VendorOrigin ??
                throw new InvalidOperationException("Vendor password reset origin is not configured.") : settings.CustomerOrigin;
            var link = new Uri(origin, $"/reset-password#id={user.Id:N}&token={encoded}").AbsoluteUri;
            try
            {
                await sender.SendAsync(user.Email ?? throw new InvalidOperationException("User email is missing."),
                    link, cancellationToken);
            }
            catch (SmtpException exception)
            {
                logger.LogError("Password reset email delivery failed for outbox message {MessageId}: {ErrorType}",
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
