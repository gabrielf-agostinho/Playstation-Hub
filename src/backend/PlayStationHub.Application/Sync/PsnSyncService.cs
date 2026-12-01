using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using PlayStationHub.Application.Abstractions;
using PlayStationHub.Application.Psn;
using PlayStationHub.Domain.Psn;

namespace PlayStationHub.Application.Sync;

public enum PsnSyncStatus
{
    Idle = 0,
    Running = 1,
    Completed = 2,

    /// <summary>Finished, but some items could not be synchronized.</summary>
    Partial = 3,

    /// <summary>Stopped by the request budget; continues at <see cref="PsnSyncSnapshot.RetryAt"/>.</summary>
    Paused = 4,
    Failed = 5,
}

public enum PsnSyncPhase
{
    Library = 0,
    Trophies = 1,
}

public sealed record PsnSyncSnapshot(
    PsnSyncStatus Status,
    PsnSyncPhase? Phase,
    int Processed,
    int? Total,
    IReadOnlyList<string> Problems,
    DateTimeOffset? StartedAt,
    DateTimeOffset? FinishedAt,
    DateTimeOffset? RetryAt,
    string? Error)
{
    public static readonly PsnSyncSnapshot Idle = new(PsnSyncStatus.Idle, null, 0, null, [], null, null, null, null);
}

/// <summary>Reports progress of a synchronization step and collects per-item problems.</summary>
public interface IPsnSyncProgress
{
    Task PhaseAsync(PsnSyncPhase phase, int? total);

    Task AdvanceAsync(int processed, int? total = null);

    void Problem(string message);
}

/// <summary>One part of a PSN synchronization (library, trophies). Runs in its own dependency scope.</summary>
public interface IPsnSyncStep
{
    PsnSyncPhase Phase { get; }

    Task RunAsync(IPsnSyncProgress progress, CancellationToken cancellationToken);
}

/// <summary>
/// Runs PSN synchronizations one at a time, on demand or periodically, and broadcasts progress. A partial failure
/// (one game) is reported and does not stop the others; running out of request budget pauses the sync.
/// Registered as a singleton.
/// </summary>
public sealed class PsnSyncService(
    IServiceScopeFactory scopes,
    IHubEventPublisher eventPublisher,
    TimeProvider timeProvider,
    ILogger<PsnSyncService> logger) : IDisposable
{
    private const int MaxProblems = 20;

    private readonly Lock _gate = new();
    private PsnSyncSnapshot _snapshot = PsnSyncSnapshot.Idle;
    private CancellationTokenSource? _run;

    public PsnSyncSnapshot Current
    {
        get
        {
            lock (_gate)
            {
                return _snapshot;
            }
        }
    }

    /// <summary>Starts a synchronization, or returns the one running.</summary>
    public async Task<PsnSyncSnapshot> StartAsync(CancellationToken cancellationToken)
    {
        PsnSyncSnapshot started;
        CancellationTokenSource run;
        lock (_gate)
        {
            if (_snapshot.Status == PsnSyncStatus.Running)
            {
                return _snapshot;
            }

            _run?.Dispose();
            _run = run = new CancellationTokenSource();
            _snapshot = started = new PsnSyncSnapshot(PsnSyncStatus.Running, null, 0, null, [], timeProvider.GetUtcNow(), null, null, null);
        }

        await eventPublisher.PsnSyncChangedAsync(started, cancellationToken).ConfigureAwait(false);
        _ = Task.Run(() => RunAsync(run.Token), CancellationToken.None);
        return started;
    }

    /// <summary>Whether the periodic synchronization should start now.</summary>
    public static bool IsPeriodicSyncDue(PsnAccount account, PsnSyncSnapshot current, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(account);
        ArgumentNullException.ThrowIfNull(current);
        if (current.Status == PsnSyncStatus.Running)
        {
            return false;
        }

        if (current is { Status: PsnSyncStatus.Paused, RetryAt: { } retryAt })
        {
            return now >= retryAt;
        }

        return account.LastLibrarySyncAt is not { } last || now - last >= TimeSpan.FromHours(account.SyncIntervalHours);
    }

    public void Dispose()
    {
        lock (_gate)
        {
            _run?.Cancel();
            _run?.Dispose();
            _run = null;
        }
    }

    private async Task RunAsync(CancellationToken cancellationToken)
    {
        var progress = new Progress(this);
        try
        {
            await using (var scope = scopes.CreateAsyncScope())
            {
                foreach (var step in scope.ServiceProvider.GetServices<IPsnSyncStep>().OrderBy(s => s.Phase))
                {
                    await step.RunAsync(progress, cancellationToken).ConfigureAwait(false);
                }
            }

            await FinishAsync(progress.HasProblems ? PsnSyncStatus.Partial : PsnSyncStatus.Completed, null, null).ConfigureAwait(false);
        }
        catch (PsnRateLimitedException exception)
        {
            logger.LogInformation("PSN sync paused by the request budget until {RetryAt}", exception.RetryAt);
            await FinishAsync(PsnSyncStatus.Paused, exception.Message, exception.RetryAt).ConfigureAwait(false);
        }
        catch (PsnAuthenticationException exception)
        {
            await FinishAsync(PsnSyncStatus.Failed, exception.Message, null).ConfigureAwait(false);
        }
        catch (PsnUnavailableException exception)
        {
            logger.LogWarning(exception, "PSN sync failed");
            await FinishAsync(PsnSyncStatus.Failed, exception.Message, null).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // The hub is stopping.
        }
        catch (Exception exception)
        {
            // Last boundary of a background task: without it the sync would appear to run forever.
            logger.LogError(exception, "PSN sync crashed");
            await FinishAsync(PsnSyncStatus.Failed, "Erro inesperado durante a sincronização. Consulte os logs do hub.", null).ConfigureAwait(false);
        }
    }

    private Task UpdateAsync(Func<PsnSyncSnapshot, PsnSyncSnapshot> change)
    {
        PsnSyncSnapshot updated;
        lock (_gate)
        {
            _snapshot = updated = change(_snapshot);
        }

        return eventPublisher.PsnSyncChangedAsync(updated, CancellationToken.None);
    }

    private async Task FinishAsync(PsnSyncStatus status, string? error, DateTimeOffset? retryAt)
    {
        await UpdateAsync(s => s with { Status = status, FinishedAt = timeProvider.GetUtcNow(), Error = error, RetryAt = retryAt }).ConfigureAwait(false);
        logger.LogInformation("PSN sync finished as {Status}", status);
    }

    private sealed class Progress(PsnSyncService service) : IPsnSyncProgress
    {
        public bool HasProblems { get; private set; }

        public Task PhaseAsync(PsnSyncPhase phase, int? total) =>
            service.UpdateAsync(s => s with { Phase = phase, Processed = 0, Total = total });

        public Task AdvanceAsync(int processed, int? total = null) =>
            service.UpdateAsync(s => s with { Processed = processed, Total = total ?? s.Total });

        public void Problem(string message)
        {
            HasProblems = true;
            lock (service._gate)
            {
                if (service._snapshot.Problems.Count < MaxProblems)
                {
                    service._snapshot = service._snapshot with { Problems = [.. service._snapshot.Problems, message] };
                }
            }
        }
    }
}
