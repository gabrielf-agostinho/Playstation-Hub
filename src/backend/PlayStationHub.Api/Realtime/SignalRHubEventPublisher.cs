using Microsoft.AspNetCore.SignalR;
using PlayStationHub.Application.Abstractions;
using PlayStationHub.Application.Consoles;
using PlayStationHub.Application.Consoles.Discovery;
using PlayStationHub.Application.Hosting;
using PlayStationHub.Application.Monitoring;
using PlayStationHub.Application.Preferences;
using PlayStationHub.Application.Psn;
using PlayStationHub.Application.RemotePlay;
using PlayStationHub.Application.Sync;

namespace PlayStationHub.Api.Realtime;

internal sealed class SignalRHubEventPublisher(IHubContext<EventsHub, IEventsClient> hubContext) : IHubEventPublisher
{
    public Task PreferencesChangedAsync(PreferencesDto preferences, CancellationToken cancellationToken) =>
        hubContext.Clients.All.PreferencesChanged(preferences);

    public Task HostSettingsChangedAsync(HostSettingsDto settings, CancellationToken cancellationToken) =>
        hubContext.Clients.All.HostSettingsChanged(settings);

    public Task ConsoleAddedAsync(ConsoleDto console, CancellationToken cancellationToken) =>
        hubContext.Clients.All.ConsoleAdded(console);

    public Task ConsoleUpdatedAsync(ConsoleDto console, CancellationToken cancellationToken) =>
        hubContext.Clients.All.ConsoleUpdated(console);

    public Task ConsoleRemovedAsync(Guid consoleId, CancellationToken cancellationToken) =>
        hubContext.Clients.All.ConsoleRemoved(consoleId);

    public Task ConsoleStatusChangedAsync(ConsoleDto console, CancellationToken cancellationToken) =>
        hubContext.Clients.All.ConsoleStatusChanged(console);

    public Task MonitoringSettingsChangedAsync(MonitoringSettingsDto settings, CancellationToken cancellationToken) =>
        hubContext.Clients.All.MonitoringSettingsChanged(settings);

    public Task RemotePlaySessionChangedAsync(RemotePlaySessionDto session, CancellationToken cancellationToken) =>
        hubContext.Clients.All.RemotePlaySessionChanged(session);

    public Task RemotePlaySettingsChangedAsync(RemotePlaySettingsDto settings, CancellationToken cancellationToken) =>
        hubContext.Clients.All.RemotePlaySettingsChanged(settings);

    public Task PsnAccountChangedAsync(PsnAccountDto? account, CancellationToken cancellationToken) =>
        hubContext.Clients.All.PsnAccountChanged(account);

    public Task GamesChangedAsync(CancellationToken cancellationToken) =>
        hubContext.Clients.All.GamesChanged();

    public Task PsnSyncChangedAsync(PsnSyncSnapshot sync, CancellationToken cancellationToken) =>
        hubContext.Clients.All.PsnSyncChanged(sync);

    public Task TrophiesChangedAsync(CancellationToken cancellationToken) =>
        hubContext.Clients.All.TrophiesChanged();

    public Task DiscoveryChangedAsync(DiscoverySnapshot discovery, CancellationToken cancellationToken) =>
        hubContext.Clients.All.DiscoveryChanged(discovery);
}
