using Microsoft.EntityFrameworkCore;
using Npgsql;
using ShopZa.Application.Inventory;

namespace ShopZa.Api.Inventory;

public sealed class StockReservationExpiryWorker(
    IServiceScopeFactory scopes,
    ILogger<StockReservationExpiryWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(1));
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                if (!await timer.WaitForNextTickAsync(stoppingToken))
                    break;
                await using var scope = scopes.CreateAsyncScope();
                var reservations = scope.ServiceProvider.GetRequiredService<IStockReservationService>();
                var expiredCount = await reservations.ReleaseExpiredAsync(stoppingToken);
                if (expiredCount > 0)
                    logger.LogInformation("Released {ReservationCount} expired stock reservations", expiredCount);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (NpgsqlException exception)
            {
                logger.LogError(exception, "Expired stock reservation cleanup failed");
            }
            catch (DbUpdateException exception)
            {
                logger.LogError(exception, "Expired stock reservation cleanup failed");
            }
            catch (TimeoutException exception)
            {
                logger.LogError(exception, "Expired stock reservation cleanup failed");
            }
            catch (InvalidOperationException exception)
            {
                logger.LogError(exception, "Expired stock reservation cleanup failed");
            }
        }
    }
}
