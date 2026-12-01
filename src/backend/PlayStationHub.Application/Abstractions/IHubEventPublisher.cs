using PlayStationHub.Application.Consoles;
using PlayStationHub.Application.Consoles.Discovery;
using PlayStationHub.Application.Hosting;
using PlayStationHub.Application.Monitoring;
using PlayStationHub.Application.Preferences;
using PlayStationHub.Application.Psn;
using PlayStationHub.Application.RemotePlay;
using PlayStationHub.Application.Sync;

namespace PlayStationHub.Application.Abstractions;

/// <summary>Pushes application events to connected clients (implemented over SignalR by the API).</summary>
public interface IHubEventPublisher
{
    Task PreferencesChangedAsync(PreferencesDto preferences, CancellationToken cancellationToken);

    Task HostSettingsChangedAsync(HostSettingsDto settings, CancellationToken cancellationToken);

    Task ConsoleAddedAsync(ConsoleDto console, CancellationToken cancellationToken);

    Task ConsoleUpdatedAsync(ConsoleDto console, CancellationToken cancellationToken);

    Task ConsoleRemovedAsync(Guid consoleId, CancellationToken cancellationToken);

    /// <summary>Sent after every check, so clients can show when the console was last verified.</summary>
    Task ConsoleStatusChangedAsync(ConsoleDto console, CancellationToken cancellationToken);

    Task MonitoringSettingsChangedAsync(MonitoringSettingsDto settings, CancellationToken cancellationToken);

    Task RemotePlaySessionChangedAsync(RemotePlaySessionDto session, CancellationToken cancellationToken);

    Task RemotePlaySettingsChangedAsync(RemotePlaySettingsDto settings, CancellationToken cancellationToken);

    /// <param name="account">Null when the account was disconnected.</param>
    Task PsnAccountChangedAsync(PsnAccountDto? account, CancellationToken cancellationToken);

    /// <summary>The game library changed; clients reload the view they are showing.</summary>
    Task GamesChangedAsync(CancellationToken cancellationToken);

    Task PsnSyncChangedAsync(PsnSyncSnapshot sync, CancellationToken cancellationToken);

    /// <summary>Synchronized trophies changed; clients reload what they show.</summary>
    Task TrophiesChangedAsync(CancellationToken cancellationToken);

    Task DiscoveryChangedAsync(DiscoverySnapshot discovery, CancellationToken cancellationToken);
}
