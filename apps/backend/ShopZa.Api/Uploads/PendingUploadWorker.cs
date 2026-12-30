using ShopZa.Infrastructure.Uploads;

namespace ShopZa.Api.Uploads;

public sealed class PendingUploadWorker(
    IServiceScopeFactory scopes, IConfiguration configuration, ILogger<PendingUploadWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!configuration.GetValue("Uploads:RetryEnabled", true)) return;
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(30));
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                await using (var cleanupScope = scopes.CreateAsyncScope())
                    await cleanupScope.ServiceProvider.GetRequiredService<PendingUploadCleanup>()
                        .RunAsync(stoppingToken);
                for (var count = 0; count < 20; count++)
                {
                    await using var scope = scopes.CreateAsyncScope();
                    if (!await scope.ServiceProvider.GetRequiredService<PendingUploadProcessor>()
                            .ProcessOneAsync(stoppingToken)) break;
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                logger.LogError(exception, "Pending upload processing failed; it will be retried.");
            }
        }
    }
}
