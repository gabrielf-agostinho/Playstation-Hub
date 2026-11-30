using PlayStationHub.Api.Realtime;
using PlayStationHub.Application.Consoles.Discovery;
using PlayStationHub.Application.History;
using PlayStationHub.Application.Monitoring;

namespace PlayStationHub.Api.Hosting;

/// <summary>
/// Runs periodic console checks at the configured interval, only while someone is connected to see them.
/// With nobody watching, checks pause and the last state turns stale instead of being refreshed for no one.
/// </summary>
internal sealed class ConsoleMonitorWorker(
    IServiceScopeFactory scopes,
    ConnectionRegistry connections,
    TimeProvider timeProvider,
    ILogger<ConsoleMonitorWorker> logger) : BackgroundService
{
    /// <summary>How often the worker re-reads settings and presence; the check interval itself is configurable.</summary>
    internal static readonly TimeSpan Tick = TimeSpan.FromSeconds(5);

    private static readonly TimeSpan PurgeInterval = TimeSpan.FromHours(1);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        DateTimeOffset? lastRun = null;
        DateTimeOffset? lastPurge = null;
        using var timer = new PeriodicTimer(Tick, timeProvider);
        do
        {
            // Retention applies whether or not anyone is watching.
            if (lastPurge is null || timeProvider.GetUtcNow() - lastPurge >= PurgeInterval)
            {
                lastPurge = timeProvider.GetUtcNow();
                await PurgeHistoryAsync(stoppingToken).ConfigureAwait(false);
            }

            if (connections.Count == 0)
            {
                continue;
            }

            try
            {
                await using var scope = scopes.CreateAsyncScope();
                var settings = await scope.ServiceProvider.GetRequiredService<MonitoringSettingsService>().GetCurrentAsync(stoppingToken).ConfigureAwait(false);
                var now = timeProvider.GetUtcNow();
                if (!settings.Enabled || (lastRun is { } last && now - last < settings.Interval))
                {
                    continue;
                }

                lastRun = now;
                await scope.ServiceProvider.GetRequiredService<ConsoleMonitorService>().CheckAllAsync(stoppingToken).ConfigureAwait(false);
            }
            catch (ConsoleNetworkException exception)
            {
                logger.LogWarning(exception, "Periodic console check could not use the network");
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                // A failed cycle must not stop monitoring for the rest of the session.
                logger.LogError(exception, "Periodic console check failed");
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken).ConfigureAwait(false));
    }

    private async Task PurgeHistoryAsync(CancellationToken stoppingToken)
    {
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<ConnectionHistoryService>().PurgeAsync(stoppingToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogError(exception, "Connection history cleanup failed");
        }
    }
}
