using System.Buffers.Text;
using System.Net.Mail;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using ShopZa.Infrastructure.Persistence;

namespace ShopZa.Api.Identity;

public sealed class AdminInvitationOutboxWorker(
    IServiceScopeFactory scopes,
    AdminInvitationSettings settings,
    ILogger<AdminInvitationOutboxWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                if (settings.Enabled)
                    await ProcessNextAsync(stoppingToken);
            }
            catch (NpgsqlException exception)
            {
                logger.LogError("Administrator invitation outbox database failure: {ErrorType}", exception.GetType().Name);
            }
            catch (DbUpdateException exception)
            {
                logger.LogError("Administrator invitation outbox database failure: {ErrorType}", exception.GetType().Name);
            }
            await Task.Delay(TimeSpan.FromSeconds(10), stoppingToken);
        }
    }

    private async Task ProcessNextAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ShopZaDbContext>();
        var sender = scope.ServiceProvider.GetRequiredService<IAdminInvitationEmailSender>();
        var protection = scope.ServiceProvider.GetRequiredService<IDataProtectionProvider>();
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var now = DateTimeOffset.UtcNow;
        var messages = await db.OutboxMessages.FromSqlInterpolated($"""
            SELECT * FROM platform."OutboxMessages"
            WHERE "ProcessedAt" IS NULL AND "Type" = {AdminInvitationService.MessageType}
              AND ("NextAttemptAt" IS NULL OR "NextAttemptAt" <= {now})
            ORDER BY "CreatedAt"
            LIMIT 1 FOR UPDATE SKIP LOCKED
            """).ToListAsync(cancellationToken);
        var message = messages.SingleOrDefault();
        if (message is null) return;

        var payload = JsonSerializer.Deserialize<AdminInvitationMessage>(message.Payload)
            ?? throw new InvalidOperationException("Invalid administrator invitation outbox payload.");
        var invitation = await db.AdminInvitations.SingleOrDefaultAsync(
            item => item.Id == payload.InvitationId, cancellationToken);
        message.Attempts++;
        if (invitation is null || invitation.AcceptedAt is not null || invitation.RevokedAt is not null ||
            invitation.ExpiresAt <= now || invitation.Email != payload.Email)
        {
            Complete(message, payload.InvitationId);
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return;
        }

        var token = protection.CreateProtector(AdminInvitationService.ProtectionPurpose)
            .Unprotect(payload.ProtectedToken);
        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
        if (!CryptographicOperations.FixedTimeEquals(
                Convert.FromHexString(hash), Convert.FromHexString(invitation.TokenHash)))
        {
            Complete(message, payload.InvitationId);
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return;
        }

        var link = new Uri(settings.Origin!, $"/admin/enroll#token={Uri.EscapeDataString(token)}").AbsoluteUri;
        try
        {
            if (invitation.IsMfaRecovery)
                await sender.SendMfaRecoveryAsync(invitation.Email, link, cancellationToken);
            else
                await sender.SendInvitationAsync(invitation.Email, link, invitation.Role, cancellationToken);
        }
        catch (SmtpException exception)
        {
            logger.LogError("Administrator invitation email delivery failed for outbox message {MessageId}: {ErrorType}",
                message.Id, exception.GetType().Name);
            message.NextAttemptAt = DateTimeOffset.UtcNow.AddMinutes(1);
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return;
        }

        Complete(message, payload.InvitationId);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    private static void Complete(OutboxMessage message, Guid invitationId)
    {
        message.Payload = JsonSerializer.Serialize(new { invitationId });
        message.ProcessedAt = DateTimeOffset.UtcNow;
    }
}
