using Microsoft.Extensions.Logging;
using PlayStationHub.Application.Abstractions;

namespace PlayStationHub.Application.Consoles.Discovery;

/// <summary>
/// Runs on-demand network scans, one at a time, and broadcasts every change of the scan to connected clients.
/// Registered as a singleton: a scan outlives the request that started it.
/// </summary>
public sealed class ConsoleDiscoveryService(
    IConsoleDiscoveryClient client,
    IHubEventPublisher eventPublisher,
    TimeProvider timeProvider,
    ILogger<ConsoleDiscoveryService> logger) : IDisposable
{
    public static readonly TimeSpan Duration = TimeSpan.FromSeconds(6);

    private readonly Lock _gate = new();
    private DiscoverySnapshot _snapshot = DiscoverySnapshot.Idle((int)Duration.TotalSeconds);
    private CancellationTokenSource? _scan;

    public DiscoverySnapshot Current
    {
        get
        {
            lock (_gate)
            {
                return _snapshot;
            }
        }
    }

    /// <summary>Starts a scan, or returns the one already running.</summary>
    public async Task<DiscoverySnapshot> StartAsync(CancellationToken cancellationToken)
    {
        DiscoverySnapshot started;
        CancellationTokenSource scan;
        lock (_gate)
        {
            if (_snapshot.Status == DiscoveryStatus.Running)
            {
                return _snapshot;
            }

            _scan?.Dispose();
            _scan = scan = new CancellationTokenSource();
            _snapshot = started = new DiscoverySnapshot(DiscoveryStatus.Running, timeProvider.GetUtcNow(), null, (int)Duration.TotalSeconds, [], null);
        }

        logger.LogInformation("Console discovery started");
        await eventPublisher.DiscoveryChangedAsync(started, cancellationToken).ConfigureAwait(false);
        _ = Task.Run(() => RunAsync(scan.Token), CancellationToken.None);
        return started;
    }

    public void Cancel()
    {
        lock (_gate)
        {
            if (_snapshot.Status == DiscoveryStatus.Running)
            {
                _scan?.Cancel();
            }
        }
    }

    public void Dispose()
    {
        lock (_gate)
        {
            _scan?.Cancel();
            _scan?.Dispose();
            _scan = null;
        }
    }

    private async Task RunAsync(CancellationToken cancellationToken)
    {
        try
        {
            await client.DiscoverAsync(Duration, OnFoundAsync, cancellationToken).ConfigureAwait(false);
            await FinishAsync(DiscoveryStatus.Completed, null).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            await FinishAsync(DiscoveryStatus.Cancelled, null).ConfigureAwait(false);
        }
        catch (ConsoleNetworkException exception)
        {
            logger.LogWarning(exception, "Console discovery failed");
            await FinishAsync(DiscoveryStatus.Failed, exception.Message).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            // Last boundary of a fire-and-forget task: without it the scan would stay "running" forever.
            logger.LogError(exception, "Console discovery crashed");
            await FinishAsync(DiscoveryStatus.Failed, "Erro inesperado durante a descoberta. Consulte os logs do hub.").ConfigureAwait(false);
        }
    }

    private async Task OnFoundAsync(DiscoveredConsole console)
    {
        DiscoverySnapshot updated;
        lock (_gate)
        {
            // The same console can answer once per network path (e.g. Ethernet and Wi-Fi on one subnet); host-id identifies it.
            if (_snapshot.Consoles.Any(c => console.HostId is not null ? c.HostId == console.HostId : c.IpAddress == console.IpAddress))
            {
                return;
            }

            _snapshot = updated = _snapshot with { Consoles = [.. _snapshot.Consoles, console] };
        }

        logger.LogInformation("Console {HostId} found at {IpAddress} ({PowerState})", console.HostId, console.IpAddress, console.PowerState);
        await eventPublisher.DiscoveryChangedAsync(updated, CancellationToken.None).ConfigureAwait(false);
    }

    private async Task FinishAsync(DiscoveryStatus status, string? error)
    {
        DiscoverySnapshot finished;
        lock (_gate)
        {
            _snapshot = finished = _snapshot with { Status = status, FinishedAt = timeProvider.GetUtcNow(), Error = error };
        }

        logger.LogInformation("Console discovery {Status} with {Count} console(s)", status, finished.Consoles.Count);
        await eventPublisher.DiscoveryChangedAsync(finished, CancellationToken.None).ConfigureAwait(false);
    }
}
