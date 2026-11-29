using PlayStationHub.Application.Hosting;
using PlayStationHub.Application.Preferences;

namespace PlayStationHub.Application.Abstractions;

/// <summary>Pushes application events to connected clients (implemented over SignalR by the API).</summary>
public interface IHubEventPublisher
{
    Task PreferencesChangedAsync(PreferencesDto preferences, CancellationToken cancellationToken);

    Task HostSettingsChangedAsync(HostSettingsDto settings, CancellationToken cancellationToken);
}
