using PlayStationHub.Application.Abstractions;
using PlayStationHub.Application.Sync;
using PlayStationHub.Domain.Psn;

namespace PlayStationHub.Api.Hosting;

/// <summary>
/// Starts the periodic PSN synchronization at the interval chosen by the user. Unlike console checks it also runs
/// with nobody connected: the data is meant to be up to date when someone opens the hub.
/// </summary>
internal sealed class PsnSyncWorker(IServiceScopeFactory scopes, PsnSyncService sync, TimeProvider timeProvider, ILogger<PsnSyncWorker> logger) : BackgroundService
{
    private static readonly TimeSpan Tick = TimeSpan.FromMinutes(5);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Tick, timeProvider);
        while (await timer.WaitForNextTickAsync(stoppingToken).ConfigureAwait(false))
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                var account = await scope.ServiceProvider.GetRequiredService<IPsnAccountRepository>().FindAsync(stoppingToken).ConfigureAwait(false);
                if (account is not { Status: PsnAccountStatus.Connected, SyncEnabled: true } || !PsnSyncService.IsPeriodicSyncDue(account, sync.Current, timeProvider.GetUtcNow()))
                {
                    continue;
                }

                logger.LogInformation("Starting periodic PSN synchronization");
                await sync.StartAsync(stoppingToken).ConfigureAwait(false);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                logger.LogError(exception, "Could not start the periodic PSN synchronization");
            }
        }
    }
}
