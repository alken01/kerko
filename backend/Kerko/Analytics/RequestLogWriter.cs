using System.Threading.Channels;
using Kerko.Infrastructure;

namespace Kerko.Analytics;

public class RequestLogWriter(
    Channel<RequestLog> channel,
    IServiceProvider serviceProvider,
    IpGeolocationService geoService,
    ILogger<RequestLogWriter> logger) : IHostedService, IAsyncDisposable
{
    private Task? _backgroundTask;
    private readonly CancellationTokenSource _cts = new();
    private bool _disposed;

    public Task StartAsync(CancellationToken cancellationToken)
    {
        _backgroundTask = Task.Run(() => DrainLoopAsync(_cts.Token), CancellationToken.None);
        return Task.CompletedTask;
    }

    public async Task StopAsync(CancellationToken cancellationToken)
    {
        try
        {
            channel.Writer.Complete();
        }
        catch (InvalidOperationException)
        {
            // already completed
        }
        try
        {
            _cts.Cancel();
        }
        catch (ObjectDisposedException)
        {
            // already disposed
        }

        if (_backgroundTask != null)
        {
            try
            {
                await _backgroundTask;
            }
            catch (OperationCanceledException)
            {
                // Expected on shutdown
            }
        }

        // Drain remaining items
        await FlushRemainingAsync();
    }

    private async Task DrainLoopAsync(CancellationToken cancellationToken)
    {
        var batch = new List<RequestLog>(50);
        DateTime? firstItemTime = null;

        while (!cancellationToken.IsCancellationRequested)
        {
            try
            {
                // Try to read with a timeout
                using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                if (firstItemTime.HasValue)
                {
                    var elapsed = DateTime.UtcNow - firstItemTime.Value;
                    var remaining = TimeSpan.FromSeconds(1) - elapsed;
                    if (remaining > TimeSpan.Zero)
                    {
                        timeoutCts.CancelAfter(remaining);
                    }
                    else
                    {
                        // 1s already elapsed, flush immediately
                        await FlushBatchAsync(batch);
                        batch.Clear();
                        firstItemTime = null;
                        continue;
                    }
                }

                try
                {
                    var item = await channel.Reader.ReadAsync(timeoutCts.Token);
                    if (firstItemTime == null)
                    {
                        firstItemTime = DateTime.UtcNow;
                    }

                    batch.Add(item);

                    if (batch.Count >= 50)
                    {
                        await FlushBatchAsync(batch);
                        batch.Clear();
                        firstItemTime = null;
                    }
                }
                catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
                {
                    // 1s timeout hit — flush
                    if (batch.Count > 0)
                    {
                        await FlushBatchAsync(batch);
                        batch.Clear();
                        firstItemTime = null;
                    }
                }
            }
            catch (ChannelClosedException)
            {
                break;
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }

        if (batch.Count > 0)
        {
            await FlushBatchAsync(batch);
        }
    }

    private async Task FlushRemainingAsync()
    {
        var batch = new List<RequestLog>(50);
        while (channel.Reader.TryRead(out var item))
        {
            batch.Add(item);
            if (batch.Count >= 50)
            {
                await FlushBatchAsync(batch);
                batch.Clear();
            }
        }

        if (batch.Count > 0)
        {
            await FlushBatchAsync(batch);
        }
    }

    private async Task FlushBatchAsync(List<RequestLog> batch)
    {
        if (batch.Count == 0)
        {
            return;
        }

        await using var scope = serviceProvider.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AnalyticsDbContext>();
        try
        {
            db.RequestLogs.AddRange(batch);
            await db.SaveChangesAsync();
        }
        catch (Exception ex)
        {
            KerkoMetrics.AnalyticsWriteFailures.Add(1);
            KerkoMetrics.AnalyticsLogsDropped.Add(batch.Count);
            logger.LogWarning(ex, "Failed to write analytics batch of {Count} items", batch.Count);
            return;
        }

        // Location is optional. Persist requests before waiting for the external lookup.
        try
        {
            await geoService.ResolveLocationsAsync(batch);
            if (db.ChangeTracker.HasChanges())
            {
                await db.SaveChangesAsync();
            }
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Logs saved but location enrichment failed");
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;

        // Cancel first so the drain loop wakes up. Swallow ObjectDisposedException
        // in case StopAsync already disposed _cts (different shutdown orderings in
        // host vs. test teardown).
        try
        { _cts.Cancel(); }
        catch (ObjectDisposedException) { }

        if (_backgroundTask != null)
        {
            try
            { await _backgroundTask.ConfigureAwait(false); }
            catch (OperationCanceledException) { }
            catch (Exception ex) { logger.LogDebug(ex, "RequestLogWriter background task faulted during dispose"); }
        }

        _cts.Dispose();
        GC.SuppressFinalize(this);
    }
}
