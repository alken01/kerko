using Microsoft.EntityFrameworkCore;

namespace Kerko.Analytics;

/// <summary>
/// Cleans expired IP cache entries daily. Request logs are kept indefinitely
/// unless Analytics:RetentionDays is explicitly set to a positive number.
/// </summary>
public class AnalyticsRetentionService(
    IServiceProvider serviceProvider,
    IConfiguration configuration,
    ILogger<AnalyticsRetentionService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var retentionDays = configuration.GetValue<int>("Analytics:RetentionDays");
        using var timer = new PeriodicTimer(TimeSpan.FromHours(24));
        do
        {
            await PruneAsync(retentionDays, stoppingToken);
        }
        while (await WaitForNextTickSafeAsync(timer, stoppingToken));
    }

    internal async Task PruneAsync(int retentionDays, CancellationToken cancellationToken)
    {
        try
        {
            await using var scope = serviceProvider.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<AnalyticsDbContext>();

            var removedLogs = 0;
            if (retentionDays > 0)
            {
                var logCutoff = DateTime.UtcNow.AddDays(-retentionDays);
                removedLogs = await db.RequestLogs
                    .Where(r => r.TimestampUtc < logCutoff)
                    .ExecuteDeleteAsync(cancellationToken);
            }

            var geoCutoff = DateTime.UtcNow - IpGeolocationService.CacheTtl;
            var removedGeo = await db.IpLocations
                .Where(c => c.CachedAtUtc < geoCutoff)
                .ExecuteDeleteAsync(cancellationToken);

            if (removedLogs > 0 || removedGeo > 0)
            {
                logger.LogInformation(
                    "Analytics retention pruned {RemovedLogs} request logs and {RemovedGeo} IP cache rows",
                    removedLogs, removedGeo);
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // shutting down
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Analytics retention prune failed");
        }
    }

    private static async Task<bool> WaitForNextTickSafeAsync(PeriodicTimer timer, CancellationToken cancellationToken)
    {
        try
        {
            return await timer.WaitForNextTickAsync(cancellationToken);
        }
        catch (OperationCanceledException)
        {
            return false;
        }
    }
}
