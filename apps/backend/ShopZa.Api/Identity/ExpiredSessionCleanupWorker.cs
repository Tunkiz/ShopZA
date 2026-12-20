using Microsoft.EntityFrameworkCore;
using Npgsql;
using ShopZa.Infrastructure.Persistence;

namespace ShopZa.Api.Identity;

public sealed class ExpiredSessionCleanupWorker(
    IServiceScopeFactory scopes,
    ILogger<ExpiredSessionCleanupWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromHours(1));
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                var db = scope.ServiceProvider.GetRequiredService<ShopZaDbContext>();
                var now = DateTimeOffset.UtcNow;
                await db.CustomerSessions.Where(session => session.ExpiresAt <= now).ExecuteDeleteAsync(stoppingToken);
                await db.AdminSessions.Where(session => session.ExpiresAt <= now).ExecuteDeleteAsync(stoppingToken);
                await db.AdminMfaChallenges.Where(challenge => challenge.ExpiresAt <= now).ExecuteDeleteAsync(stoppingToken);
                await db.AdminInvitations.Where(invitation => invitation.ExpiresAt <= now &&
                    invitation.AcceptedAt == null && invitation.RevokedAt == null)
                    .ExecuteUpdateAsync(setters => setters.SetProperty(invitation => invitation.RevokedAt, now), stoppingToken);
                await db.VendorMfaChallenges.Where(challenge => challenge.ExpiresAt <= now).ExecuteDeleteAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (NpgsqlException exception)
            {
                logger.LogError(exception, "Expired session cleanup failed");
            }
            catch (DbUpdateException exception)
            {
                logger.LogError(exception, "Expired session cleanup failed");
            }
            catch (TimeoutException exception)
            {
                logger.LogError(exception, "Expired session cleanup failed");
            }
        }
    }
}
