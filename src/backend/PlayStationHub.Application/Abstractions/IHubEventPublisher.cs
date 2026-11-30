using PlayStationHub.Application.Consoles;
using PlayStationHub.Application.Consoles.Discovery;
using PlayStationHub.Application.Hosting;
using PlayStationHub.Application.Preferences;

namespace PlayStationHub.Application.Abstractions;

/// <summary>Pushes application events to connected clients (implemented over SignalR by the API).</summary>
public interface IHubEventPublisher
{
    Task PreferencesChangedAsync(PreferencesDto preferences, CancellationToken cancellationToken);

    Task HostSettingsChangedAsync(HostSettingsDto settings, CancellationToken cancellationToken);

    Task ConsoleAddedAsync(ConsoleDto console, CancellationToken cancellationToken);

    Task ConsoleUpdatedAsync(ConsoleDto console, CancellationToken cancellationToken);

    Task ConsoleRemovedAsync(Guid consoleId, CancellationToken cancellationToken);

    Task DiscoveryChangedAsync(DiscoverySnapshot discovery, CancellationToken cancellationToken);
}
