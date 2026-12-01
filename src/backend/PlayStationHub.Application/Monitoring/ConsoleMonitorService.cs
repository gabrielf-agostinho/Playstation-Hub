using Microsoft.Extensions.Logging;
using PlayStationHub.Application.Abstractions;
using PlayStationHub.Application.Consoles;
using PlayStationHub.Domain.Consoles;
using PlayStationHub.Domain.History;

namespace PlayStationHub.Application.Monitoring;

/// <summary>Checks consoles on the network and records what was observed.</summary>
public sealed class ConsoleMonitorService(
    IGameConsoleRepository consoles,
    MonitoringSettingsService settings,
    IConsoleProbe probe,
    IConnectionHistoryRepository history,
    Games.PlayActivityRecorder playActivity,
    IUnitOfWork unitOfWork,
    IHubEventPublisher eventPublisher,
    TimeProvider timeProvider,
    ILogger<ConsoleMonitorService> logger)
{
    public async Task<ConsoleDto?> CheckAsync(Guid consoleId, CancellationToken cancellationToken)
    {
        var console = await consoles.FindAsync(consoleId, cancellationToken).ConfigureAwait(false);
        if (console is null)
        {
            return null;
        }

        var window = (await settings.GetCurrentAsync(cancellationToken).ConfigureAwait(false)).FreshnessWindow;
        return await CheckAsync(console, window, cancellationToken).ConfigureAwait(false);
    }

    public async Task CheckAllAsync(CancellationToken cancellationToken)
    {
        var window = (await settings.GetCurrentAsync(cancellationToken).ConfigureAwait(false)).FreshnessWindow;
        foreach (var console in await consoles.ListAsync(cancellationToken).ConfigureAwait(false))
        {
            await CheckAsync(console, window, cancellationToken).ConfigureAwait(false);
        }
    }

    private async Task<ConsoleDto> CheckAsync(GameConsole console, TimeSpan window, CancellationToken cancellationToken)
    {
        var result = await probe.ProbeAsync(console.IpAddress, cancellationToken).ConfigureAwait(false);
        var now = timeProvider.GetUtcNow();
        var previousState = console.LastKnownState;
        var changed = console.RecordCheck(new ConsoleCheck(now, result.PowerState, result.HostId, result.AnsweredPing, result.RunningAppName, result.RunningAppTitleId));
        history.Add(ConnectionEvent.ForCheck(console, now));
        if (changed)
        {
            history.Add(ConnectionEvent.ForStateChange(console, previousState, now));
        }

        await playActivity.ObserveAsync(console, cancellationToken).ConfigureAwait(false);
        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        if (changed)
        {
            logger.LogInformation(
                "Console {ConsoleId} is now {State} (network {Reachability})",
                console.Id,
                console.LastKnownState,
                console.Reachability);
        }

        if (console.IdentityMismatch)
        {
            logger.LogWarning("Console {ConsoleId}: another console ({ReportedHostId}) answers at {IpAddress}", console.Id, result.HostId, console.IpAddress);
        }

        var dto = ConsoleDto.From(console, now, window);
        await eventPublisher.ConsoleStatusChangedAsync(dto, cancellationToken).ConfigureAwait(false);
        return dto;
    }
}
